module Starter.FileSearchEngine.Clipboard

open Avalonia.Input.Platform

let mutable clipboard: IClipboard = unbox null
