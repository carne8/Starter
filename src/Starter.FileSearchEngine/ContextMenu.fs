namespace Starter.FileSearchEngine

open System.Collections.ObjectModel
open System.IO
open System.Threading.Tasks
open Avalonia.Input.Platform
open Starter.SearchEngine

type FileContextMenuLoader(path) =
    interface IContextMenuLoader with
        member this.LoadItems _platformHandle =
            [| { new IContextMenuEntry with
                    member _.Status = ContextMenuStatus.Loaded
                    member _.Id = null
                    member _.Name = "Open"
                    member _.Description = null
                    member _.Keywords = [| "launch"; "start" |]
                    member _.Icon = StarterIconSource.Empty
                    member _.Invoke() = Helpers.openFile path; null }

               { new IContextMenuEntry with
                    member _.Status = ContextMenuStatus.Loaded
                    member _.Id = null
                    member _.Name = "Open containing folder"
                    member _.Description = null
                    member _.Keywords = [| "folder"; "directory" |]
                    member _.Icon = StarterIconSource.Empty
                    member _.Invoke() =
                        path
                        |> Path.GetDirectoryName
                        |> ValueOption.ofObj
                        |> ValueOption.defaultValue path
                        |> Helpers.openFile
                        null }

               { new IContextMenuEntry with
                    member _.Status = ContextMenuStatus.Loaded
                    member _.Id = null
                    member _.Name = "Copy path"
                    member _.Description = null
                    member _.Keywords = [| "path" |]
                    member _.Icon = StarterIconSource.Empty
                    member _.Invoke() =
                        path
                        |> Clipboard.clipboard.SetTextAsync
                        |> ignore
                        null } |]
            |> ObservableCollection
            |> Task.FromResult
