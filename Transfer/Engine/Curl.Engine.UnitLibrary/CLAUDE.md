# Curl.Engine.UnitLibrary

The managed transfer engine (ADR-0506): the code that runs a transfer, which `Curl.Console`,
`Curl.Api` and `Libcurl` all drive. Namespace `Curl.Engine`.

## Rules

- Never reference `Curl.Console`, `Libcurl` or `Curl.Api`: the engine sits beneath all three.
- Never reference `Curl.Cli.UnitLibrary`. The engine reads only the easy option groups
  (`Curl.Api`'s `Easy*Options` records and the engine's own `EngineToolOptions`,
  `EngineTransferSettings` and `EngineTraceComponents`), which `Curl.Console` builds from the
  command line.
- What only the curl tool does stays in `Curl.Console`.
- Its tests live in `Curl.Engine.UnitTests`.

## How it works

`Internals.md` describes the code. It is long: search it for the type, option or `CURLOPT_` name
you are changing and read only that part. Describe new behaviour there, never in this file, which
holds rules only.
