module Starter.FileSearchEngine.Logger

open Serilog

let mutable logger: ILogger = unbox null
