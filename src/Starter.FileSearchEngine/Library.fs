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

    let queryFiles (ct: CancellationToken) onNewItems maxResultNumber (query: string) =
        let proc =
            ProcessStartInfo(
                "locate",
                query,
                RedirectStandardOutput = true
            )
            |> Process.Start
            |> function
                | null -> failwith "Failed to start locate"
                | p -> p


        Task.Run<unit>(fun () -> task {
            try
                let n = 100
                let mutable l = Array.zeroCreate<SearchResult> n
                let mutable i = 0
                let mutable c = 0

                while not ct.IsCancellationRequested &&
                      not proc.StandardOutput.EndOfStream &&
                      (match maxResultNumber with None -> true | Some m -> c < m) do

                    match! proc.StandardOutput.ReadLineAsync() with
                    | null -> ()
                    | line ->
                        l[i] <- FileSearchResult(line)
                        i <- i+1
                        c <- c+1
                        if i = n then
                            l :> _ seq |> onNewItems
                            l <- Array.zeroCreate n
                            i <- 0

                if i <> 0 then
                    ArraySegment(l, 0, i)
                    :> _ seq
                    |> onNewItems
            with
            | :? ObjectDisposedException -> ()
            | exn -> raise exn
        }) |> ignore

        ct.Register(fun () -> proc.Dispose()) |> ignore


    override this.Id = nameof FileSearchEngine
    override this.Name = "Files"
    override this.Icon = StarterIconSource.Empty // TODO: Add icon
    override this.Activators = activators.Value
    override this.BufferResults = true

    override this.Search(query, cancellationToken, activator) =
        if String.IsNullOrEmpty query then
            Array.empty, Observable.Empty()
        else
            let results = new Subject<_>()

            cancellationToken.Register(fun () -> results.Dispose()) |> ignore

            query |> queryFiles
                cancellationToken
                results.OnNext
                (match activator with
                 | null -> Some 10
                 | _ -> None)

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
