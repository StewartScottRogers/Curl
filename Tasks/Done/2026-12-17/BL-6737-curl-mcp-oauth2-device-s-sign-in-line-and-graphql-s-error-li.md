---
id: BL-6737
title: curl-mcp: --oauth2-device's sign-in line and GraphQL's error lines go to the run's stderr writer, not Console.Error
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/OAuth2/Curl.Extension.OAuth2.UnitLibrary/Options/OAuth2Options.cs, Extended/Features/GraphQl/Curl.Extension.GraphQl.UnitLibrary/GraphQlTransferHook.cs]
requirement: none
created: 2026-12-11
completed: 2026-12-12
---
# BL-6737 — curl-mcp: --oauth2-device's sign-in line and GraphQL's error lines go to the run's stderr writer, not Console.Error

## Goal

Through curl-mcp, the `--oauth2-device` sign-in line (ADR-1045) and GraphQL's error lines reach the `curl` tool's `standardError`, as they reach stderr on the command line; no extension writes to `Console.Error`/`Console.Out` directly.

## Context

Reported by the Surly book against curl-mcp 0.4.0-preview.19. The output-side twin of BL-6735 (ADR-1633, which gave hooks the run's stdin through `TransferHookServices.StandardInput`). A sweep found two hooks binding `Console.Error`: `OAuth2Options.cs:87` and `GraphQlTransferHook.cs:33`. Give hooks the run's stderr writer the same way (for example `TransferHookServices.StandardError`) and route both through it.

The report, verbatim:

> # Curl bug report, 2026-12-11 21:10
> 
> Found while writing and revising the book's `oauth2-get-a-token-and-call-an-api-from-an-agent` against **curl-mcp 0.4.0-preview.17 and 0.4.0-preview.19** from nuget.org (preview.19 is Curl 9ed47f879c), win-x64. It breaks the recipe on Linux, macOS and Windows in the book's CI (run 48915186341). Found on 2026-12-10 (book task 0502) and not filed then; this report files it. Earlier reports this batch: 2026-12-10T2315, 2026-12-11T0530, 0920, 1720 and 1800.
> 
> | # | Area | Finding | Severity |
> |---|---|---|---|
> | 1 | curl-mcp, `curl` tool, `--oauth2-device` | The device flow's sign-in line goes to the curl-mcp host's own standard error (its log), not to the tool's `standardError`, so the agent never sees the URL and code it must show the user | High: an agent cannot complete the device flow |
> 
> ## 1. The sign-in line goes to the host's stderr
> 
> The device flow prints one line for the user, for example `To sign in, open https://login.example/device and enter the code WDJB-MJHT`. The console writes it to standard error, as Curl ADR-1045 and the docs say. Through curl-mcp's `curl` tool, the line is in neither `standardOutput` nor `standardError` of the answer (with and without `-sS`). It appears only on the curl-mcp process's own standard error, which an MCP client sees, if at all, as host log output. The lane's reading of the source: `OAuth2Options` binds `Console.Error` instead of the runner's error writer, so the same likely holds for any extension writing to `Console.Error`. (The `--ws-repl` stdin fault, BL-6735, is the same pattern on the input side.)
> 
> Repro: the book's `token-server.py` stand-in (device grant), then the curl-mcp tool `curl` with `args ["-sS", "--oauth2-device", "http://127.0.0.1:<port>/device", "--oauth2-client-id", "app", "http://127.0.0.1:<port2>/hello.txt"]`. Observed: `exitCode` 0, the transfer done, and no sign-in line in `standardError`; the line is on curl-mcp's stderr. The console with the same arguments prints it on standard error.
> 
> Expected: the line in the tool's `standardError`, as the console does, so an agent can pass the URL and code to its user.
> 
> Book task that waits on this: 0525. Its `device-sign-in` claim stays as the docs say and breaks until a curl-mcp release has the fix.
> 

## Acceptance criteria

- [x] Hooks receive the run's stderr writer through the extension contracts; OAuth2 and GraphQL use it, with unit tests asserting the lines reach a fake writer.
- [x] A Curl.Mcp unit test shows the `--oauth2-device` sign-in line in the `curl` tool's `standardError`.
- [x] No extension under `Extended/` references `Console.Error`, `Console.Out` or `Console.Write*` at run time (generated source text excepted, noted).
- [x] Changed libraries stay at 100% line and branch coverage, complexity <= 10.
- [x] After the fix reaches a green `master`, the next `v0.4.0-preview.N` is tagged and the surly session is told.

## Notes

- ADR-1635: TransferHookServices.StandardError (TextWriter, default TextWriter.Null) beside StandardInput; CurlComposition builds one UTF-8 AutoFlush writer over the run's standardError stream on all three runner paths; OAuth2TransferHook and GraphQlTransferHook write to it; Curl.Api gives Null.
- Tests: OAuth2 264 pass, GraphQl 19, Abstractions 183, Curl.Mcp 717 (new: device sign-in line in the tool's standardError), Curl.Console 3765, Curl.Api 1127, Conformance.Extended 1739; all green.
- Gates: Measure-CodeQuality -Library OAuth2 + GraphQl: 0 failing members. Abstractions and Console measured from cobertura of their own UnitTests: changed members (TransferHookServices.ForHandler, CreateRunner x3, CreateNetworkTransferDispatch, CreateDialingTransferDispatch, CreateTransferDispatch, ExtensionTransferHooksOf, ExtensionHandlerHooksOf, HookStandardErrorOver) 100% line and branch; no branch added to any method (complexity unchanged, helper is 1). Curl.Mcp.UnitLibrary not changed.
- Sweep: no Console.Error/Out/Write* left under Extended/ at run time (CodeGeneration's is generated source text).
- Open: tagging criterion left unticked (needs green master).

Tagged v0.4.0-preview.21 at master b443eae8f0 on 2026-12-12; release run 48946383195 pushed the 16 packages to nuget.org; the surly session was told.

## Log

- 2026-12-11: Created.
- 2026-12-11: Backlog -> Doing. Criteria at claim: 48ef419e 77159509 6e26ca98 cb14a239 2f292a9f.
- 2026-12-11: Doing -> Blocked. waiting for the preview tag
- 2026-12-12: Blocked -> Doing. Criteria at claim: 48ef419e 77159509 6e26ca98 cb14a239 2f292a9f.
- 2026-12-12: Doing -> Done. v0.4.0-preview.21 released; surly told
