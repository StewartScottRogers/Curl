---
id: BL-6733
title: Curl.Api: structured-fields' typed result reaches the response and its -v lines reach Debug; CurlRequest sets --log-level and --log-file
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Api/Curl.Api/Composition, Hosts/Api/Curl.Api/ResponseBodies/ResponseBodyStream.cs, Hosts/Api/Curl.Api/Messages/CurlResponse.cs, Hosts/Api/Curl.Api/Messages/CurlClient.SendAsync.cs, Hosts/Api/Curl.Api/Client/CurlClient.cs, Hosts/Api/Curl.Api/README.md, Hosts/Api/Curl.Api.UnitLibrary/Info/TransferInfo.cs, Hosts/Api/Curl.Api.UnitTests/Composition, Transfer/Engine/Curl.Engine.UnitLibrary/ManagedCurlEngine.cs, Transfer/Engine/Curl.Engine.UnitLibrary/ManagedEngineSharedState.cs, Transfer/Engine/Curl.Engine.UnitLibrary/TransferInfoFromReport.cs, Documentation/Planning/Decisions]
requirement: none
created: 2026-12-11
completed: 2026-12-11
---
# BL-6733 — Curl.Api: structured-fields' typed result reaches the response and its -v lines reach Debug; CurlRequest sets --log-level and --log-file

## Goal

A C# program can read the structured-fields hook's typed output from the response and hear its -v info lines through CurlRequest.Debug, and can turn on curl's own diagnostic log (--log-level, --log-file) through a Curl.Api member writing the lines the console writes.

## Context

Reported by the Surly book against Curl.Api 0.4.0-preview.19 (Z:\repos\Surly\Documentation\Bug-Reports\2026-12-11T1720-Curl-bug-report.md, Surly commit cbbca5cd); the console twin verifies, so the gap is Curl.Api's. Related: ADR-1625 (ExtensionOptions), BL-6724, BL-6726. Narrow `touches` to the files changed when claiming.

The report's section, verbatim:

> ## 3. `structured-fields`: no way to read the typed result
> 
> `ExtensionOptions = [new("structured-fields", null)]` is accepted (status 200) against a server sending `Cache-Status: ExampleCache; hit; ttl=30` and `Priority: u=1, i`. But `CurlRequest.Debug` hears only the usual `Text`, `HeaderOut`, `HeaderIn` and `DataIn` pieces, with no `* Structured field` line, and neither `CurlResponse` (`StatusCode`, `ReasonPhrase`, `Version`, `Headers`, `Trailers`, `Info`, `Body`) nor `TransferInfo` has a member for the hook's output. Asked: the typed text on the response (a property, or the hook's `-w` values), and the hook's `-v` info lines through `Debug`.
> 
> ## 4. No member for the diagnostic log
> 
> `ExtensionOptions` with `log-level` or `log-file` throws `CurlException` 2 `FailedInit`, "option --log-level: is unknown": they are core options, not extension options, and no `CurlRequest` or `CurlClient` member sets them. `CurlRequest.Debug` is the `-v` trace (CURLOPT_DEBUGFUNCTION), a different feature. Asked: for example `CurlRequest.LogLevel` and `LogFile`, or a `CurlClient.Create` parameter, writing the lines the console writes.

## Acceptance criteria

- [x] The goal above holds, proven by MSTest unit tests in Curl.Api.UnitTests (fakes, no network) that reproduce the report first.
- [x] Behaviour, refusals and exit codes match the console; any design choice is recorded in an ADR.
- [x] Curl.Api's XML docs and README describe the change with one example; `--ai-help` is unchanged unless a command-line option changed.
- [x] Curl.Api stays at 100% line and branch coverage, complexity <= 10.
- [x] After the fix reaches a green `master`, the next `v0.4.0-preview.N` is tagged and the surly session is told.

## Notes

- Decided under ADR-1631 (Decided by Claude under Stewart's delegation).
- (a) The hook's `-v` info lines already reached `CurlRequest.Debug` before this task, as `CurlInfoType.Text` pieces; they lack the `* ` the tool prefixes, as every libcurl debug-callback info line does, so the report's "no `* Structured field` line" was that prefix. Pinned by tests (fake extension scheme, and a loopback HTTP server) and documented; no code change. The typed output is new: `TransferInfo.ExtensionResults` (engine fills it from `TransferReport.ExtensionWriteOutValues`) and `CurlResponse.ExtensionResults`, a live case-insensitive map filled by `ResponseBodyStream` before the body ends (complete once the body is read to its end), for any extension that offers `-w` values.
- (b) `CurlClientOptions.LogLevel` (`CurlLogLevel?`) and `LogFile`; `CurlClient.Create` opens `ClientDiagnosticLog` with the console's rules (level alone: stderr; file alone: Info; None: no file; UTF-8 no BOM, 0600) over `DiagnosticLogWriter`, passes it to the new `ManagedCurlEngine(handlers, hooks, diagnosticLog)` constructor (handle host and transports), closes it in `DisposeAsync`. An unopenable file logs nothing and sets `CurlClient.LogFileOpenFailed`.
- Gates: `Measure-CodeQuality.ps1 -Library Curl.Api`: 100% line, 100% branch, 492 members, 0 failing, worst CRAP 10. Every new method is complexity 3 or less. Engine changes are covered by the new `ManagedCurlEngineExtensionTests` and `TransferInfoFromReportTests` cases (both sides of each new branch).
- Tests: Curl.Api.UnitTests 1097 passed, Curl.Engine.UnitTests 3498 passed, Curl.Console.UnitTests 3763 passed, Curl.Conformance.Extended.UnitTests 1739 passed; builds with -warnaserror clean.
- Left unticked: the tagging criterion (the next `v0.4.0-preview.N` after the fix reaches a green master).

Tagged v0.4.0-preview.20 at master 702468ac14 on 2026-12-11; release run 48937235576 pushed the 16 packages to nuget.org; the surly session was told.

## Log

- 2026-12-11: Created.
- 2026-12-11: Backlog -> Doing. Criteria at claim: 99cb23b8 6a3d53d6 5433d2d1 a921fbe8 2f292a9f.
- 2026-12-11: Doing -> Blocked. waiting for the preview tag
- 2026-12-11: Blocked -> Doing. Criteria at claim: 99cb23b8 6a3d53d6 5433d2d1 a921fbe8 2f292a9f.
- 2026-12-11: Doing -> Done. v0.4.0-preview.20 released; surly told
