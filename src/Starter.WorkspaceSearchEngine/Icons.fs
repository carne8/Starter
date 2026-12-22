module Starter.WorkspaceSearchEngine.Icons

open Avalonia.Media.Imaging
open Starter.SearchEngine

open System.IO

open Avalonia
open Avalonia.Media
open Avalonia.Svg.Skia
open Avalonia.Threading


let private createSearchEngineIcon lightMode =
    let pen =
        Pen(
            (if lightMode then Brushes.Black else Brushes.White),
            1.5,
            lineCap = PenLineCap.Round,
            lineJoin = PenLineJoin.Round
        )

    let group = DrawingGroup()

    group.Children.Add(GeometryDrawing(Pen = pen, Geometry = RectangleGeometry(Rect(3, 3, 8, 18), 1, 1)))
    group.Children.Add(GeometryDrawing(Pen = pen, Geometry = StreamGeometry.Parse "F1 M7 3v18"))
    group.Children.Add(GeometryDrawing(Pen = pen, Geometry = StreamGeometry.Parse "F1 M20.4 18.9c.2.5-.1 1.1-.6 1.3l-1.9.7c-.5.2-1.1-.1-1.3-.6L11.1 5.1c-.2-.5.1-1.1.6-1.3l1.9-.7c.5-.2 1.1.1 1.3.6Z"))

    DrawingImage(group, Viewbox = Rect(0, 0, 24, 24))

let searchEngineIcon =
    Dispatcher.UIThread.Invoke(fun () ->
        StarterIconSource(createSearchEngineIcon true, createSearchEngineIcon false)
    )

type Icon =
    | VsCode
    | VsCodeInsiders
    | Zed
    | Rider
    | PyCharm
    | IntelliJ
    | GoLand
    | PhpStorm
    | WebStorm
    | RubyMine
    | RustRover
    | CLion
    | AndroidStudio
    | WindowsTerminal

    static member getFile i =
        match i with
        | VsCode -> "vscode.svg"
        | VsCodeInsiders -> "vscode-insiders.svg"
        | Zed -> "zed.png"
        | Rider -> "Rider.svg"
        | PyCharm -> "PyCharm.svg"
        | IntelliJ -> "IntelliJ_IDEA.svg"
        | GoLand -> "GoLand.svg"
        | PhpStorm -> "PhpStorm.svg"
        | WebStorm -> "WebStorm.svg"
        | RubyMine -> "RubyMine.svg"
        | RustRover -> "RustRover.svg"
        | CLion -> "CLion.svg"
        | AndroidStudio -> "Android_Studio.svg"
        | WindowsTerminal -> "windows-terminal.svg"

    static member isPng i = i = Zed

let loadIcon pluginPath icon =
    let iconFile = Path.Combine(pluginPath, "Images", Icon.getFile icon)

    if Icon.isPng icon then
        let image = Dispatcher.UIThread.Invoke(fun () -> new Bitmap(iconFile))
        StarterIconSource(image, image)
    else
        let svg = Dispatcher.UIThread.Invoke(fun () -> SvgImage(Source = SvgSource.Load iconFile))
        StarterIconSource(svg, svg)
