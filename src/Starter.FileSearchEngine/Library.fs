module Starter.FileSearchEngine

open System
open System.Collections.Generic
open System.Diagnostics
open System.IO
open System.Threading
open System.Threading.Tasks
open Avalonia.Media.Imaging
open Avalonia.Svg.Skia
open R3
open Starter.SearchEngine
open FsToolkit.ErrorHandling

module Icons =
    open Avalonia
    open Avalonia.Media
    open Avalonia.Threading

    let private createIcon lightMode =
        let pen =
            Pen(
                (if lightMode then Brushes.Black else Brushes.White),
                1.5,
                lineCap = PenLineCap.Round,
                lineJoin = PenLineJoin.Round
            )

        let group = DrawingGroup()
        group.Children.Add(GeometryDrawing(Pen = pen, Geometry = StreamGeometry.Parse "F1 M10.7 20H4a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h3.9a2 2 0 0 1 1.69.9l.81 1.2a2 2 0 0 0 1.67.9H20a2 2 0 0 1 2 2v4.1"))
        group.Children.Add(GeometryDrawing(Pen = pen, Geometry = StreamGeometry.Parse "F1 m21 21-1.9-1.9"))
        group.Children.Add(GeometryDrawing(Pen = pen, Geometry = EllipseGeometry(RadiusX = 3, RadiusY = 3, Center = Point(17, 17))))

        DrawingImage(group, Viewbox = Rect(0, 0, 24, 24))

    let icon =
        Dispatcher.UIThread.Invoke(fun () ->
            StarterIconSource(createIcon true, createIcon false)
        )

module private StarterIconSource =
    let fromSvgSource svgSource =
        try
            let svg = SvgImage(Source = svgSource)
            StarterIconSource(svg, svg)
        with exn ->
            // logger.Warning $"Failed to load svg: {exn}"
            StarterIconSource.Empty

    let fromPng iconFile =
        try
            use stream = File.OpenRead iconFile
            let bmp = Bitmap.DecodeToWidth(stream, 128)
            StarterIconSource(bmp, bmp)
        with exn ->
            // logger.Warning $"Failed to load icon {iconFile}: {exn}"
            StarterIconSource.Empty

let private loadSvgSource (path: string) =
    let svg = File.ReadAllText path
    let builder = Text.StringBuilder(svg.Length)

    let mutable lastCharWasDigit = false
    for i = 0 to svg.Length-1 do
        let c = svg[i]

        if lastCharWasDigit && c = '-' then
            builder.Append ' ' |> ignore

        builder.Append c |> ignore
        lastCharWasDigit <- Char.IsDigit c

    SvgSource.LoadFromSvg (builder.ToString())

let iconCache = Dictionary<string, StarterIconSource>()

type FileSearchResult(path: string) =
    inherit SearchResult()

    let icon =
        lazy (
            try
                voption {
                    let file = Gio.FileHelper.NewForPath(path)
                    let info = file.QueryInfo("standard::icon", Gio.FileQueryInfoFlags.None, null)
                    let! icon = info.GetIcon()

                    let! display = Gdk.Display.GetDefault()
                    let theme = Gtk.IconTheme.GetForDisplay(display)
                    let paintable = theme.LookupByGicon(icon, 128, 1, Gtk.TextDirection.Ltr, Gtk.IconLookupFlags.None)
                    let! iconFile = paintable.GetFile()
                    let! iconPath = iconFile.GetPath()

                    match iconCache.TryGetValue iconPath with
                    | true, i -> return i
                    | false, _ ->
                        let i =
                            match Path.GetExtension iconPath with
                            | ".svg" ->
                                iconPath
                                |> loadSvgSource // This is taking time
                                |> StarterIconSource.fromSvgSource
                            | _ -> StarterIconSource.fromPng iconPath

                        iconCache.Add(iconPath, i)
                        return i

                }
                |> ValueOption.defaultValue Icons.icon
            with e ->
                printfn "%A" e.Message // TODO: Use logger
                Icons.icon
        )

    member this.Path = path

    override this.Id = path
    override this.Name = path
    override this.Priority = ResultPriority.Search
    override this.Icon = icon.Value

type FileSearchEngine() as this =
    inherit DynamicSearchEngine()

    let activators = lazy [| DefaultSearchEngineActivator(this) :> SearchEngineActivator |]

    let getAllMatchingFiles (ct: CancellationToken) basename onLoaded (query: string) =
        let proc =
            ProcessStartInfo(
                "locate",
                [| if basename then "--basename"
                   "--ignore-case"
                   query |],
                RedirectStandardOutput = true
            )
            |> Process.Start
            |> function
                | null -> failwith "Failed to start locate"
                | p -> p

        Task.Run<unit>(fun () -> task {
            try
                let results = List<_>(100)
                while not proc.StandardOutput.EndOfStream do
                    let! line = proc.StandardOutput.ReadLineAsync()
                    match line with
                    | null -> ()
                    | line when File.Exists line || Directory.Exists line ->
                        line
                        |> FileSearchResult
                        :> SearchResult
                        |> results.Add
                    | _ -> ()

                if not ct.IsCancellationRequested then
                    results
                    :> _ seq
                    |> onLoaded
            with
            | :? ObjectDisposedException -> ()
            | exn -> raise exn
        }) |> ignore

        ct.Register(fun () -> proc.Dispose()) |> ignore


    override this.Id = nameof FileSearchEngine
    override this.Name = "Files"
    override this.Icon = Icons.icon
    override this.Activators = activators.Value
    override this.BufferResults = true

    override this.Search(query, cancellationToken, _) =
        if String.IsNullOrEmpty query || query.Length <= 3 then
            Array.empty, Observable.Empty()
        else
            let results = new Subject<_>()
            cancellationToken.Register(fun () -> results.Dispose()) |> ignore

            getAllMatchingFiles
                cancellationToken
                (not (query.EndsWith '/'))
                results.OnNext
                query

            Array.empty, results

    override this.SearchResultSelected(selectedSearchResult) =
        match selectedSearchResult with
        | :? FileSearchResult as res ->
            ProcessStartInfo("xdg-open", res.Path, UseShellExecute = true)
            |> Process.Start
            |> function null -> () | d -> d.Dispose()
        | _ -> ()

type Factory(pluginDirectory) =
    inherit SearchEngineFactory(pluginDirectory)

    override this.LoadSearchEngineIds() = [| nameof FileSearchEngine |]
    override this.LoadSearchEngine(searchEngineId, pluginConfigDirectory, logger, clipboard) =
        Gio.Module.Initialize()
        Gdk.Module.Initialize()
        Gtk.Module.Initialize()

        FileSearchEngine(), null
