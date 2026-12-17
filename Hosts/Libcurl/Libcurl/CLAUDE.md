# Libcurl

The libcurl-faithful programming interface to Curl (ADR-0506), named without the `Curl.` prefix to
match upstream's library. Root namespace `Libcurl`; each area is a folder and namespace, with its
tests in the same folder of `Libcurl.UnitTests`. `README.md` is its nuget.org package page.

## Rules

- Reference `Curl.Api.UnitLibrary` and `Curl.Engine.UnitLibrary` only. The engine reference is
  for `CurlGlobal.Init(flags)` (ADR-0579); every other member takes its `ICurlEngine` from the
  library, so tests inject fakes. Never reference `Curl.Api` or a protocol library.
- `CurlLibrary` is `partial`: a handle area adds its public creating method as a part in its own
  folder, over the internal `Create*` methods in `Global`.
- Tests that count inits use `CurlGlobal.InitCounting` with their own `GlobalInitCounter`, never
  the process-wide count, since tests run in parallel.
- Every list-valued option setter copies the list when it is set; a new one must copy too.
- An info reader is a named method in an explicit `new EasyInfoReader(...)`: a lambda or cached
  method group counts against the adding method's complexity.
- The gap office parses `Misc/ErrorText/CurlEasyErrorText.cs` by path and by its
  `[CurlExitCode.X] = "..."` lines (BL-2449): keep the file's name and that line shape.

## How it works

`Internals.md` describes the code. It is long: search it for the type, option or `CURLOPT_` name
you are changing and read only that part. Describe new behaviour there, never in this file, which
holds rules only.
