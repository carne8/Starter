module Starter.FileSearchEngine

open System
open System.Collections.Generic
open System.Diagnostics
open System.Threading
open System.Threading.Tasks
open R3
open Starter.SearchEngine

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

    member this.Path = path

    override this.Id = path
    override this.Name = path
    override this.Priority = ResultPriority.Search
    override this.Icon = Icons.icon

type FileSearchEngine() as this =
    inherit DynamicSearchEngine()

    let activators = lazy [| DefaultSearchEngineActivator(this) :> SearchEngineActivator |]

    let getAllMatchingFiles (ct: CancellationToken) onDone (query: string) =
        let proc =
            ProcessStartInfo(
                "locate",
                [| "--basename"; "--ignore-case"; query |],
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
                    | line ->
                        line
                        |> FileSearchResult
                        :> SearchResult
                        |> results.Add

                if not ct.IsCancellationRequested then
                    results
                    :> _ seq
                    |> onDone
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

            getAllMatchingFiles cancellationToken results.OnNext query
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
        FileSearchEngine(),
        null
