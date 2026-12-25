---
id: BL-6735
title: curl-mcp: --ws-repl (and any extension) reads the curl tool's stdin, not the MCP host's standard input
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/WebSocketRepl, Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/Transfer/TransferHookServices.cs, Extended/Abstractions/Curl.Extension.Abstractions.UnitTests, Hosts/Curl/Curl.Console/CurlComposition.cs, Hosts/Curl/Curl.Console.UnitTests, Hosts/Mcp/Curl.Mcp.UnitTests, Documentation/Planning/Decisions]
requirement: none
created: 2026-12-11
completed: 2026-12-11
---
# BL-6735 — curl-mcp: --ws-repl (and any extension) reads the curl tool's stdin, not the MCP host's standard input

## Goal

Through curl-mcp, `--ws-repl` reads the `curl` tool's `stdin` (and on the command line the process's stdin), sends each line, and ends the session at the input's end, as the console does; no extension reads the host process's standard input directly.

## Context

Reported by the Surly book against curl-mcp 0.4.0-preview.19 (Surly master); it breaks the book's ws-repl agent recipe on every platform. `WebSocketReplExtension.cs:20` reads a static `Console.OpenStandardInput()`, which in curl-mcp is the MCP transport. The fix is to give extensions the transfer's own stdin (the source `-d @-` reads) through the extension contracts, and to sweep every extension for direct Console stdin/stdout use. Widen `touches` when claiming.

The report, verbatim:

> # Curl bug report, 2026-12-11 18:00
> 
> Found while revising the book's `ws-repl-try-a-websocket-server-by-hand-from-an-agent` against **curl-mcp 0.4.0-preview.19** from nuget.org (Curl 9ed47f879c), win-x64; preview.17 does the same. It breaks the recipe on Linux, macOS and Windows in the book's CI. Earlier reports this batch: 2026-12-10T2315, 2026-12-11T0530, 2026-12-11T0920, 2026-12-11T1720.
> 
> | # | Area | Finding | Severity |
> |---|---|---|---|
> | 1 | curl-mcp, `curl` tool, `--ws-repl` | The REPL ignores the tool's `stdin`: it reads the host process's own standard input (the MCP transport), so it never sends a message and the call times out | High: `--ws-repl` cannot be used by an agent |
> 
> ## 1. `--ws-repl` reads the MCP host's stdin, not the tool's
> 
> The `curl` tool's description says `stdin` is what curl reads, and `-d @-` does read it. But the WebSocket REPL reads a static `Console.OpenStandardInput()` (source `Curl.Extension.WebSocketRepl`, `WebSocketReplExtension.cs:20` at 9ed47f879c), which in curl-mcp is the MCP transport. That never ends, so the REPL waits until `-m` runs out, after the upgrade, without sending a frame, not even the close.
> 
> Repro:
> 
> ```
> surl --ws-echo ws://127.0.0.1:18765/ &
> curl -s "mcp+stdio://localhost/<path to Curl.Mcp.exe>" \
>   -d '{"name":"curl","arguments":{"args":["-sS","-m","5","--ws-repl","ws://127.0.0.1:18765/chat"],"stdin":"hello\n"}}'
> printf 'hello\n' | curl -sS -m 5 --ws-repl ws://127.0.0.1:18765/chat; echo "exit $?"
> ```
> 
> Observed: the tool gives `exitCode` 28, "Connection timed out after 5005 milliseconds", empty `standardOutput`; surl's exchanges show the upgrade and no frames. The console prints `hello` and exits 0.
> 
> Expected: the REPL reads the same input the other options do, the tool's `stdin` in curl-mcp (and the process's stdin on the command line), and ends the session at its end, as the console does.
> 
> Book task that waits on this: 0528 (`revise-ws-repl-try-a-websocket-server-by-hand-from-an-agent-timeout`). The recipe now claims only what the tool does today (the upgrade, exit 28, no frames); its six reply cases come back when a curl-mcp release reads `stdin`.
> 

## Acceptance criteria

- [x] `--ws-repl` reads its input from the transfer's stdin source supplied through the extension contracts, not `Console`; a unit test drives it with a fake stdin and asserts the frames sent and the session's end.
- [x] A Curl.Mcp unit test shows the `curl` tool's `stdin` reaching `--ws-repl` (`hello` echoed, exit 0).
- [x] No extension under `Extended/` reads `Console.OpenStandardInput`/`Console.In` directly (or writes `Console.Out` where the tool captures output); each found is routed the same way, or the task Notes say why it is safe.
- [x] Changed libraries stay at 100% line and branch coverage, complexity <= 10.
- [x] After the fix reaches a green `master`, the next `v0.4.0-preview.N` is tagged and the surly session is told.

## Notes

Cause: `WebSocketReplExtension` held a static `Lazy` over `Console.OpenStandardInput()`; in curl-mcp that is the MCP
transport, while the `curl` tool's `stdin` is the run's `standardInput` stream (what `-d @-` reads).

Fix (ADR-1633): `TransferHookServices.StandardInput` (default `Stream.Null`) carries the run's standard input to every
transfer hook. `CurlComposition` passes it on the executable's, the given-connector and the dialing (curl-mcp) paths;
`--ws-repl` reads `services.StandardInput` per transfer through `WebSocketReplExtension.LinesOver(Stream)`, one shared
line reader per stream, so `--next` groups still share a pending line; the UTF-8 decoding is unchanged. `Curl.Api` gives
`Stream.Null` (a `CurlRequest` has no stdin). `InProcessCurlCommandRunner` takes its `ITcpDialer` so a unit test runs the
tool's `--ws-repl` over an in-memory echo server (`EchoWebSocketTcpDialer`).

Sweep of `Extended/` for `Console.In`, `OpenStandardInput`, `Console.Out` and `OpenStandardOutput`: the only hit is
`CodeGeneration`'s `Console.OpenStandardOutput`, which is text inside the C# source it generates for the user, not a call
the extension makes. No other extension reads Console input.

Tests: WebSocketRepl 110 passed; Abstractions 181; Curl.Mcp 716 (two new: stdin echoed with exit 0, no stdin ends at
once); Curl.Console 3764 (+1: the run's stdin reaches the hook); Conformance.Extended 1739.
Gates: `Measure-CodeQuality.ps1 -Library Curl.Extension.WebSocketRepl.UnitLibrary,Curl.Mcp` 0 failing members;
Curl.Extension.Abstractions.UnitLibrary package from the cobertura XML: line 100%, branch 100%; changed methods have
complexity 8 or less. Curl.Console (Measure-CodeQuality -Library Curl.Console): line 100%, branch 100%, 0 failing members, worst CRAP 10.

Left open: the tagging criterion (after the fix reaches a green `master`, tag the next `v0.4.0-preview.N`, tell the surly session).

Tagged v0.4.0-preview.20 at master 702468ac14 on 2026-12-11; release run 48937235576 pushed the 16 packages to nuget.org; the surly session was told.

## Log

- 2026-12-11: Created.
- 2026-12-11: Backlog -> Doing. Criteria at claim: d4765ce9 71f7f163 db81aa8b cb14a239 2f292a9f.
- 2026-12-11: Claimed and fixed in an in-session lane (ADR-1633); blocked waiting for the preview tag.
- 2026-12-11: Doing -> Blocked. waiting for the preview tag
- 2026-12-11: Blocked -> Doing. Criteria at claim: d4765ce9 71f7f163 db81aa8b cb14a239 2f292a9f.
- 2026-12-11: Doing -> Done. v0.4.0-preview.20 released; surly told
