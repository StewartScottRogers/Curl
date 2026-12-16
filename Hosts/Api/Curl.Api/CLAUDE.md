# Curl.Api

The .NET-idiomatic programming interface to Curl (ADR-0506). Namespace `Curl.Api`, and
`Curl.Api.Errors` for `Errors/`. Its tests live in `Curl.Api.UnitTests`.

## Rules

- Reference `Curl.Api.UnitLibrary` (the seam), `Curl.Extension.Composition.UnitLibrary` (only for
  the extensions' handlers and hook catalogues; ADR-0999, ADR-1071, ADR-1625),
  `Curl.Cli.UnitLibrary` (only for curl's option names and refusal texts; ADR-1625) and
  `Curl.Engine.UnitLibrary` (only for `ManagedCurlEngine` and its `EngineExtensionHooks` in
  `Composition/`), nothing else. Never reference `Libcurl` or a protocol library.
- `README.md` (BL-2513) is the usage guide and the nuget.org page. Each of its `csharp` blocks
  follows a `<!-- sample: name -->` line and is identical to the source between the matching
  `// <sample name>` markers in `Hosts/Api/Curl.Api.UnitTests/Readme/ReadmeSamples.cs`: change a
  sample in both places. `ReadmeTests` also fails when a public type of `Curl.Api` is not named
  in backticks in the README.

## How it works

`Internals.md` describes the code. It is long: search it for the type, option or `CURLOPT_` name
you are changing and read only that part. Describe new behaviour there, never in this file, which
holds rules only.
