module Starter.FileSearchEngine.FileIcons

open System
open System.Collections.Generic
open System.IO
open Avalonia.Media.Imaging
open Avalonia.Svg.Skia
open Starter.FileSearchEngine.Logger
open Starter.SearchEngine
open FsToolkit.ErrorHandling

module private StarterIconSource =
    let fromSvgSource svgSource =
        try
            let svg = SvgImage(Source = svgSource)
            StarterIconSource(svg, svg)
        with exn ->
            logger.Warning(exn, "Failed to load svg")
            StarterIconSource.Empty

    let fromPng iconFile =
        try
            use stream = File.OpenRead iconFile
            let bmp = Bitmap.DecodeToWidth(stream, 128)
            StarterIconSource(bmp, bmp)
        with exn ->
            logger.Warning(exn, "Failed to load icon {IconFile}", iconFile)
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

let private iconCache = Dictionary<string, StarterIconSource>()

let getFileIcon path =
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
                        |> loadSvgSource
                        |> StarterIconSource.fromSvgSource
                    | _ -> StarterIconSource.fromPng iconPath

                iconCache.Add(iconPath, i)
                return i
        }
    with exn ->
        logger.Error(exn, "Failed to find icon for {File}", path)
        ValueNone
