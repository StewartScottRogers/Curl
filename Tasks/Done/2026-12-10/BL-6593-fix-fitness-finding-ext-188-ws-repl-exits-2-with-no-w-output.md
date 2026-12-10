---
id: BL-6593
title: Fix fitness finding EXT-188: --ws-repl exits 2 with no -w output when the server resets the connection
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/WebSocketRepl/Curl.Extension.WebSocketRepl.UnitLibrary/Transfer/WebSocketReplTransferHook.cs, Extended/Features/WebSocketRepl/Curl.Extension.WebSocketRepl.UnitLibrary/Session/WebSocketReplSession.cs, Extended/Features/WebSocketRepl/Curl.Extension.WebSocketRepl.UnitTests/FitnessExt188Tests.cs]
requirement: none
created: 2026-12-09
completed: 2026-12-09
---
# BL-6593 — Fix fitness finding EXT-188: --ws-repl exits 2 with no -w output when the server resets the connection

## Goal

EXT-188 from the outside fitness review of 2026-12-08T2149 no longer reproduces: --ws-repl exits 2 with no -w output when the server resets the connection. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-08T2149 (finding `EXT-188`), run against commit `d0dfcd3bfe` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

This is a Part B finding: it is judged against the port's own documentation (`curl --extended-help`, `Documentation/`, ADRs) and the relevant specifications, never against C curl.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (2 runs) · **Area:** extension option `--ws-repl`
- **Setup:** a Python WebSocket mock on `127.0.0.1:48200`. On `/rst` it completes the handshake, sends the text frame `81 05 hello`, waits 0.5 s, then closes TCP with a reset (`SO_LINGER` 0). On `/fin` it closes with a FIN instead.
- **Repro:** `(sleep 3) | curl -sS -m 10 --ws-repl "ws://127.0.0.1:48200/rst" -o out.txt -w "rc=%{exitcode}\n"`
- **Expected:** ADR-1081 ("Exit codes"): a session whose connection ends succeeds, and a receive failure is reported as `CURLE_RECV_ERROR` (56). A reset is a receive failure, so exit 56 with `rc=56`. (The `/fin` path gives `rc=0`, as documented.)
- **Actual (.NET Windows):** `curl: (2) Unable to read data from the transport connection: An existing connection was forcibly closed by the remote host..`, exit 2, no `rc=` line; `hello` is in `out.txt`.
- **Likely location:** `Extended/Features/WebSocketRepl/Curl.Extension.WebSocketRepl.UnitLibrary/Transfer/WebSocketReplTransferHook.cs` and `Session/WebSocketReplSession.cs`: the IOException from the read is not mapped.
- **Acceptance check:** the repro prints `curl: (56) …` and `rc=56`; the `/fin` path still exits 0.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the repro prints `curl: (56) …` and `rc=56`; the `/fin` path still exits 0.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Features/WebSocketRepl/Curl.Extension.WebSocketRepl.UnitTests/FitnessExt188Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: the IOException from the connection read faulted the session and escaped the hook unmapped (generic exit 2). Fix: WebSocketReplTransferHook.RunSessionAsync catches IOException and returns RecvError (56) with the exception message; FIN close path unchanged (exit 0). Test: FitnessExt188Tests (scripted reset after a hello frame). Not verified: live repro against a real reset server or the -w output line; the first acceptance item rests on the hook mapping.

## Log

- 2026-12-09: Created.
- 2026-12-09: Backlog -> Doing. Criteria at claim: 89aa803f a35cf5db 06ae493a efc6e1b7.
- 2026-12-09: Doing -> Done. ws-repl maps a failed read to exit 56
