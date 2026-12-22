module Starter.WorkspaceSearchEngine.WorkspaceSources.Zed

open System.Collections.Generic
open Microsoft.Data.Sqlite
open Starter.WorkspaceSearchEngine
open Starter.WorkspaceSearchEngine.WorkspaceSources.Common

open System
open System.IO
open System.Text
open System.Diagnostics
open R3

/// Capitalize the drive letter on Windows
let private formatFilePath (path: string) =
    if OperatingSystem.IsWindows() then
        let stringBuilder = StringBuilder(path.Length)

        path[0]
        |> Char.ToUpperInvariant
        |> stringBuilder.Append
        |> ignore

        stringBuilder.Append(path, 1, path.Length-1) |> ignore
        stringBuilder.ToString()
    else
        path

let private formatRemoteName (remote: string) =
    let linuxIdx = remote.IndexOf("linux", StringComparison.InvariantCultureIgnoreCase)

    match linuxIdx with
    | -1 -> remote
    | i ->
        let sb = StringBuilder(remote)
        sb.Remove(0, 1) |> ignore
        sb.Insert(0, Char.ToUpper remote[0]) |> ignore

        sb.Remove(i, 1) |> ignore
        sb.Insert(i, 'L') |> ignore
        sb.ToString()

let private findWorkspaceDbPath () =
    let path = Path.Combine(
        Environment.GetFolderPath Environment.SpecialFolder.LocalApplicationData,
        "zed/db/0-stable/db.sqlite"
    )

    match path |> File.Exists with
    | true -> Some path
    | false -> None

let private openWorkspace zedPath (args: string seq) =
    ProcessStartInfo(zedPath, args)
    |> Process.Start
    |> function null -> () | d -> d.Dispose()

let loadWorkspaces configPath zedPath =
    task {
        use sqlite = new SqliteConnection($"Data Source={configPath}")
        do! sqlite.OpenAsync()

        use command = sqlite.CreateCommand()
        command.CommandText <- "SELECT paths FROM workspaces"

        use! reader = command.ExecuteReaderAsync()
        let workspaces = List<_>()

        while! reader.ReadAsync() do
            let path = reader.GetString 0
            if Directory.Exists path then
                { Id = path
                  Name = Path.GetFileName path
                  Path = path
                  Open = fun () -> openWorkspace zedPath [| path |] }
                |> workspaces.Add

        return workspaces :> _ seq
    }

let detectWorkspaceChanges (configPath: string) =
    let watcher =
        new FileSystemWatcher(
            configPath |> Path.GetDirectoryName,
            configPath |> Path.GetFileName,
            NotifyFilter = (NotifyFilters.FileName ||| NotifyFilters.LastWrite),
            IncludeSubdirectories = true,
            EnableRaisingEvents = true
        )

    Observable.Merge(
        watcher.Renamed.ToObservable().Select(ignore),
        watcher.Changed.ToObservable().Select(ignore)
    ).Debounce(TimeSpan.FromMilliseconds 300L),
    watcher :> IDisposable


let findZed () =
    match OperatingSystem.IsLinux() with
    | true -> findCommandPath "zed"
    | false ->
        failwith "Not implemented" // TODO: Add Windows support
        // let relativeInstallPath =
        //     match insiders with
        //     | false -> "Microsoft VS Code\\Code.exe"
        //     | true -> "Microsoft VS Code Insiders\\Code - Insiders.exe"
        //
        // seq {
        //     Path.Combine("C:\\Program Files", relativeInstallPath)
        //     Path.Combine("C:\\Program Files (x86)", relativeInstallPath)
        //     Path.Combine(
        //         Environment.SpecialFolder.LocalApplicationData |> Environment.GetFolderPath,
        //         "Programs",
        //         relativeInstallPath
        //     )
        // }
        // |> Seq.tryFind File.Exists

let builder: WorkspaceSourceBuilder =
    { Id = "zed"
      Name = "Zed"
      LoadIcon = fun pluginPath -> Icons.loadIcon pluginPath Icons.Zed
      FindExecutablePath = findZed
      FindWorkspacesDb = findWorkspaceDbPath
      LoadWorkspaces = loadWorkspaces
      GetChangesObservable = detectWorkspaceChanges }
