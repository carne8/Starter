namespace Starter.FileSearchEngine

open System
open System.Collections.Generic
open System.Diagnostics
open System.IO
open System.Threading
open System.Threading.Tasks
open R3
open Starter.SearchEngine
open Starter.FileSearchEngine
open Starter.FileSearchEngine.Logger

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

type FileSearchResult(path: string) =
    inherit SearchResult()

    let icon =
        lazy
            path
            |> FileIcons.getFileIcon
            |> ValueOption.defaultValue Icons.icon

    member this.Path = path

    override this.Id = path
    override this.Name = path
    override this.Priority = ResultPriority.Search
    override this.Icon = icon.Value
    override this.ContextMenuLoader = FileContextMenuLoader(path)

type UniqueFileSearchResult(path) =
    inherit FileSearchResult(path)
    override _.Priority = ResultPriority.Unique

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
                RedirectStandardOutput = true,
                RedirectStandardError = true
            )
            |> Process.Start

        match proc with
        | null -> logger.Error "Failed to start locate"
        | proc ->

        Task.Run<unit>(fun () -> task {
            try
                let results = List<_>(100)
                let lines = proc.ReadAllLinesAsync(ct)
                let enumerator = lines.GetAsyncEnumerator()

                while! enumerator.MoveNextAsync() do
                    match enumerator.Current.Content with
                    | _ when enumerator.Current.StandardError -> ()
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
            | :? ObjectDisposedException
            | :? TaskCanceledException -> ()
            | exn -> raise exn
        }) |> ignore

        ct.Register(fun () -> proc.Dispose()) |> ignore


    override this.Id = nameof FileSearchEngine
    override this.Name = "Files"
    override this.Icon = Icons.icon
    override this.Activators = activators.Value
    override this.BufferResults = true

    override this.Search(query, cancellationToken, activator) =
        if String.IsNullOrEmpty query then
            Array.empty, Observable.Empty()

        elif Directory.Exists query then // Display children
            query
            |> Directory.EnumerateFileSystemEntries
            |> Seq.map (fun p -> p |> FileSearchResult :> SearchResult),
            Observable.Empty()

        elif File.Exists query then // Display file
            query
            |> UniqueFileSearchResult
            :> SearchResult
            |> Array.singleton
            :> _ seq,
            Observable.Empty()

        elif (isNull activator && query.Length <= 3) then
            Array.empty, Observable.Empty()

        else // Lookup files and directories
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
        | :? FileSearchResult as res -> Helpers.openFile res.Path
        | _ -> ()

type Factory(pluginDirectory) =
    inherit SearchEngineFactory(pluginDirectory)

    override this.LoadSearchEngineIds() =
        if OperatingSystem.IsWindows() then
            Array.empty
        else
            [| nameof FileSearchEngine |]

    override this.LoadSearchEngine(_, _, logger, clipboard) =
        Logger.logger <- logger
        Clipboard.clipboard <- clipboard

        Gio.Module.Initialize()
        Gdk.Module.Initialize()
        Gtk.Module.Initialize()

        FileSearchEngine(), null
