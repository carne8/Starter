namespace Starter.FileSearchEngine

open System
open System.Diagnostics
open System.Threading
open System.Threading.Tasks
open R3
open Starter.SearchEngine

type FileSearchResult(path: string) =
    inherit SearchResult()

    member this.Path = path

    override this.Id = path
    override this.Name = path
    override this.Priority = ResultPriority.Search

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
                let! output = proc.StandardOutput.ReadToEndAsync(ct)
                let results =
                    output.Split(Environment.NewLine)
                    |> Array.choose (fun line ->
                        if String.IsNullOrWhiteSpace line then
                            None
                        else
                            line
                            |> FileSearchResult
                            :> SearchResult
                            |> Some
                    )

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
    override this.Icon = StarterIconSource.Empty // TODO: Add icon
    override this.Activators = activators.Value

    override this.Search(query, cancellationToken, _) =
        if String.IsNullOrEmpty query then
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
