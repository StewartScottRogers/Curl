---
id: BL-6738
title: Curl.Api: CurlRequest.StandardInput and StandardError reach extension hooks, and ws-repl ends cleanly with no input (preview.20 regression)
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Api/Curl.Api, Hosts/Api/Curl.Api.UnitLibrary/Options/EasyOptions.cs, Hosts/Api/Curl.Api.UnitTests/Composition, Hosts/Api/Curl.Api/README.md, Extended/Features/WebSocketRepl, Documentation/Planning/Decisions]
requirement: none
created: 2026-12-12
completed: 2026-12-12
---
# BL-6738 — Curl.Api: CurlRequest.StandardInput and StandardError reach extension hooks, and ws-repl ends cleanly with no input (preview.20 regression)

## Goal

A C# program can feed an extension's stdin (`--ws-repl`) and receive its stderr lines (`--oauth2-device`'s sign-in line, GraphQL errors) through new `CurlRequest.StandardInput` and `CurlRequest.StandardError` members, and a ws-repl session with no input ends cleanly instead of crashing the process.

## Context

Reported by the Surly book as a preview.20 regression. ADR-1633 (BL-6735) gave hooks `TransferHookServices.StandardInput` and Curl.Api passes `Stream.Null`; ADR-1635 (BL-6737, preview.21) did the same for `StandardError` with `TextWriter.Null`. So a C# program can no longer feed ws-repl (it worked on preview.19 by reading the process stdin) and cannot see the device sign-in line. Worse, with no input the C# client dies with an unhandled exception (0xE0434352) instead of ending the session. Add both members (null keeps today's empty defaults) and make the REPL's end-of-input path end the session cleanly everywhere.

The report, verbatim:

> # Curl bug report, 2026-12-12 01:10
> 
> Found by the book's CI on **Curl.Api 0.4.0-preview.20** from nuget.org (Curl 702468ac14), on Linux, macOS and Windows (Surly CI run 48944375801), in `ws-repl-try-a-websocket-server-by-hand-in-csharp`, which verified on preview.19. Follows the report of 2026-12-11T1800 (BL-6735, Curl ADR-1633). Earlier reports this batch: 2026-12-10T2315, 2026-12-11T0530, 0920, 1720, 1800 and 2110.
> 
> | # | Area | Finding | Severity |
> |---|---|---|---|
> | 1 | Curl.Api, `ws-repl` extension option | Since ADR-1633, Curl.Api gives the REPL no standard input (`Stream.Null`) and `CurlRequest` has no member for one, so a C# program cannot send the REPL a line; the book's program, which fed it through its own process's stdin, now exits with an unhandled exception after the upgrade | High: `--ws-repl` is unusable from Curl.Api, and it worked on preview.19 |
> 
> ## 1. No way to give a Curl.Api request its standard input
> 
> ADR-1633 fixed curl-mcp by having extensions read `TransferHookServices.StandardInput`, and decided: "`Curl.Api` gives its hooks no standard input (`Stream.Null`): a `CurlRequest` has no stdin, and reading the host process's would be the same defect. A `--ws-repl` request through the API therefore ends its session at once." The curl-mcp half is right (the book's agent recipe passes on preview.20). But the Curl.Api half took away the only way a C# program had to drive the REPL, and put nothing in its place.
> 
> The book's C# twin starts a copy of itself as the client and writes each line to that copy's standard input; the client sends `new CurlRequest(HttpMethod.Get, "ws://127.0.0.1:<port>/chat") { ExtensionOptions = [new("ws-repl", null)] }` and copies `response.Body` to its output. On preview.19 it typed `hello` and read `hello` back, then a binary line, a ping and a close. On preview.20, every scenario prints the first `typed:` line and an empty `reply:`, and the client process exits 3762504530 (0xE0434352, an unhandled .NET exception), not with a `CurlException` and not with the session simply ended. Repro: the recipe's `program.cs` (scenario `session`) against `surl --ws-echo ws://127.0.0.1:<port>/`.
> 
> Asked:
> 1. A `CurlRequest` member for the transfer's standard input, for example `CurlRequest.StandardInput` (a `Stream`, default empty), passed to the hooks' `TransferHookServices.StandardInput`, so a program can feed `ws-repl` (and `-d @-`-like uses) as curl-mcp's tool `stdin` does.
> 2. Whatever the hooks get, a REPL session with no input ends cleanly (the close, then the response), not with an unhandled exception in the caller's process.
> 
> Book task that waits on this: the C# twin's revision (filed on the book's board when this report is filed). The recipe stays as it is meanwhile, broken in CI, so the regression stays visible.
> 

## Acceptance criteria

- [x] `CurlRequest.StandardInput` (Stream?) reaches `TransferHookServices.StandardInput`; a Curl.Api unit test feeds ws-repl lines and sees the frames sent.
- [x] `CurlRequest.StandardError` (TextWriter?) reaches `TransferHookServices.StandardError`; a Curl.Api unit test sees the oauth2-device sign-in line.
- [x] A ws-repl session with empty input sends the close frame and ends without an exception, on every host (Curl.Api, console, curl-mcp); the crash is reproduced by a test first.
- [x] An ADR (or addendum to ADR-1633/1635) records the members; XML docs and the Curl.Api README show an example.
- [x] Changed libraries stay at 100% line and branch coverage, complexity <= 10.
- [x] After the fix reaches a green `master`, the next `v0.4.0-preview.N` is tagged and the surly session is told.

## Notes

Notes (2026-12-12): ADR-1636. Members: `CurlRequest.StandardInput`/`StandardError`, `EasyOptions.ExtensionStandardInput`/`ExtensionStandardError`, passed in `ExtensionHookActivation.HooksFor`. The crash did not reproduce with a clean loopback peer (answering, silent or closing); the one failing path, reproduced first by `WebSocketReplSessionPeerGoneTests`, was the end-of-input close failing with an IOException on a connection the peer had ended, which escaped `WebSocketReplSession.AwaitStoppedAsync` ahead of the receive outcome. Fixed there (all hosts share it). The oauth2-device criterion is tested with a recording hook writing to `services.StandardError`, not a real device flow. Gates: Measure-CodeQuality -Library Curl.Api, Curl.Api.UnitLibrary, WebSocketRepl.UnitLibrary: 0 failing members. Fast tests green: Curl.Api, WebSocketRepl, OAuth2, Curl.Mcp, Curl.Console, Conformance.Extended. Extension.Abstractions change is XML docs only.

Tagged v0.4.0-preview.22 at master 221305525a on 2026-12-12; release run 48964786043 pushed the 16 packages to nuget.org; the surly session was told. The surly session later traced the 0xE0434352 crash to the book's own program (an IOException writing to the client's stdin after the client had ended its session), not Curl.

## Log

- 2026-12-12: Created.
- 2026-12-12: Backlog -> Doing. Criteria at claim: 9fa25e5c 0dac6b71 199abf4f 14b0c6b9 cb14a239 2f292a9f.
- 2026-12-12: Doing -> Blocked. waiting for the preview tag
- 2026-12-12: Blocked -> Doing. Criteria at claim: 9fa25e5c 0dac6b71 199abf4f 14b0c6b9 cb14a239 2f292a9f.
- 2026-12-12: Doing -> Done. v0.4.0-preview.22 released; surly told
