namespace Starter.FileSearchEngine

open System
open System.Diagnostics
open System.Threading.Tasks
open R3
open Starter.SearchEngine

type FileSearchResult(path: string) =
    inherit SearchResult()
    override this.Id = path
    override this.Name = path
    override this.Priority = ResultPriority.Search

type FileSearchEngine() as this =
    inherit DynamicSearchEngine()

    let activators = lazy [| DefaultSearchEngineActivator(this) :> SearchEngineActivator |]

    override this.Id = nameof FileSearchEngine
    override this.Name = "Files"
    override this.Icon = StarterIconSource.Empty // TODO: Add icon
    override this.Activators = activators.Value

    override this.Search(query, cancellationToken, activator) =
        if isNull activator || String.IsNullOrEmpty query then
            Array.empty, Observable.Empty()
        else
            let results = new Subject<_>()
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

                    while not cancellationToken.IsCancellationRequested &&
                          not proc.StandardOutput.EndOfStream do

                        match! proc.StandardOutput.ReadLineAsync() with
                        | null -> ()
                        | line ->
                            l[i] <- FileSearchResult(line)
                            i <- i+1
                            if i = n then
                                l :> _ seq |> results.OnNext
                                l <- Array.zeroCreate n
                                i <- 0

                    if i <> 0 then
                        ArraySegment(l, 0, i)
                        :> _ seq
                        |> results.OnNext
                with
                | :? ObjectDisposedException -> ()
                | exn -> raise exn
            }) |> ignore

            cancellationToken.Register(fun () ->
                proc.Dispose()
                results.Dispose()
            ) |> ignore

            Array.empty, results

    override this.SearchResultSelected(selectedSearchResult) =
        ()

type Factory(pluginDirectory) =
    inherit SearchEngineFactory(pluginDirectory)

    override this.LoadSearchEngineIds() = [| nameof FileSearchEngine |]
    override this.LoadSearchEngine(searchEngineId, pluginConfigDirectory, logger, clipboard) =
        FileSearchEngine(),
        null
