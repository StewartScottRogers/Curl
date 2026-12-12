# ADR-1631: Curl.Api returns an extension's write-out values on the response and sets the diagnostic log on the client

- Status: Accepted
- Date: 2026-12-11
- Task: BL-6733 (the Surly book's report of 2026-12-11T1720, sections 3 and 4)
- Decided by Claude under Stewart's delegation.
- Builds on ADR-1625 (`CurlRequest.ExtensionOptions`) and ADR-0222 (the diagnostic log).

## Context

The Surly book sent `ExtensionOptions = [new("structured-fields", null)]` and found nothing of the hook's output in
`Curl.Api`: no `* Structured field` line in `CurlRequest.Debug` and no member of `CurlResponse` or `TransferInfo`
carrying the typed text the console prints for `-v` and `-w '%{structured_fields}'`. It also found no way to set
curl's core `--log-level` and `--log-file`, which `ExtensionOptions` refuses as core options.

## Decision

**Hook info lines.** Nothing was missing: a hook's `ReportInfo` already reaches `CurlRequest.Debug` as a
`CurlInfoType.Text` piece, because `Debug` makes the transfer verbose and the engine's context carries the debug
callback's events. What the book looked for was the `* ` the tool prefixes when it prints an info line; libcurl's
debug callback never has it, and `Curl.Api` follows libcurl, so `Text` pieces stay "the bytes `-v` prints minus its
prefix" (ADR-1341). The line is `Structured field Priority: Dictionary of 2: u=Integer 1; i=Boolean true` plus a line
feed. A test pins it over the managed engine, with a fake extension scheme and with a loopback HTTP server.

**Hook values.** The values a transfer hook gives `-w` (`TransferReport.ExtensionWriteOutValues`, ADR-1130) are one
read-only map, by variable name, for any extension and not a member per extension:

- `TransferInfo.ExtensionResults` (`IReadOnlyDictionary<string, string>`, default empty), filled by the engine's
  `TransferInfoFromReport` from the report as `curl -w '%{name}'` reads them.
- `CurlResponse.ExtensionResults`, the same map, case-insensitive on the name. `TransferInfo` on a response is a snapshot
  from when `SendAsync` returned, before the body ends, and the hooks run after the transfer, so the response's map is
  a live one the body stream fills from the handle's info just before the end of the body is announced: it is complete
  once `Body` has been read to its end, as `Trailers` is. A transfer that failed leaves it empty.

**Diagnostic log.** The log is the client's, as the command line's is the run's:
`CurlClientOptions.LogLevel` (`CurlLogLevel?`: `None`, `Error`, `Warning`, `Info`, `Verbose`, numbered as
`DiagnosticLogLevel`) and `LogFile`. `CurlClient.Create(options)` opens it with the console's rules
(`ClientDiagnosticLog`, the console's `RunDiagnosticLog` over `Curl.Output`'s `DiagnosticLogWriter`): a level
alone writes to standard error; a file alone is level `Info`; `None` creates nothing; the file is created or
truncated, UTF-8 without a byte order mark, mode `0600`; the client closes it on `DisposeAsync`. A file that cannot be
opened is not an error, as on the command line (ADR-0222 decision 4): there is no log, and `CurlClient.LogFileOpenFailed`
says so in place of the tool's warning on standard error. The engine takes the log as a new `ManagedCurlEngine`
constructor parameter, put on the handles' `EasyTransferHost` (the transfer context every handler writes to) and on
the transports' authenticators and security contexts, so a component writes the same lines under the same names as
under the console. A client built over a caller's engine (`new CurlClient(engine)`) has no log: the engine is the caller's.

It is on the client and not the request because the console's log is one per run and the file is opened and closed
once; a per-request log would open a file per transfer and need the body stream to own it. Lines the console's runner
writes itself (the command line accepted, a transfer done at `info`) have no counterpart in an API with no command line.

## Consequences

- An extension that offers write-out values needs nothing in `Curl.Api`; its names appear in
  `CurlResponse.ExtensionResults` the day it registers them.
- `TransferInfo` grows a member, so `Libcurl` (which maps it to `CURLINFO_*`) ignores it and equality compares the map
  by reference.
- Reading `ExtensionResults` before the body ends sees a map that may still be empty; the XML docs and README say so.
