module Starter.FileSearchEngine.Helpers

open System.Diagnostics

let openFile (path: string) =
    ProcessStartInfo("xdg-open", path, UseShellExecute = true)
    |> Process.Start
    |> function null -> () | d -> d.Dispose()
