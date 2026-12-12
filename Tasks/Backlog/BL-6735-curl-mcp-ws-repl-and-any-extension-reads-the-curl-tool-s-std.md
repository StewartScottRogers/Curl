---
id: BL-6735
title: curl-mcp: --ws-repl (and any extension) reads the curl tool's stdin, not the MCP host's standard input
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/WebSocketRepl]
requirement: none
created: 2026-12-11
completed:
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

- [ ] `--ws-repl` reads its input from the transfer's stdin source supplied through the extension contracts, not `Console`; a unit test drives it with a fake stdin and asserts the frames sent and the session's end.
- [ ] A Curl.Mcp unit test shows the `curl` tool's `stdin` reaching `--ws-repl` (`hello` echoed, exit 0).
- [ ] No extension under `Extended/` reads `Console.OpenStandardInput`/`Console.In` directly (or writes `Console.Out` where the tool captures output); each found is routed the same way, or the task Notes say why it is safe.
- [ ] Changed libraries stay at 100% line and branch coverage, complexity <= 10.
- [ ] After the fix reaches a green `master`, the next `v0.4.0-preview.N` is tagged and the surly session is told.

## Notes

## Log

- 2026-12-11: Created.
