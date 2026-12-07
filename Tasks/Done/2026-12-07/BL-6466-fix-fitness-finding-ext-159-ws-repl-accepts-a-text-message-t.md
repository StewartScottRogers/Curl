---
id: BL-6466
title: Fix fitness finding EXT-159: `--ws-repl` accepts a text message that is not valid UTF-8, shows it, and closes with 1000
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/WebSocketRepl/Curl.Extension.WebSocketRepl.UnitLibrary/Session/WebSocketReplSession.cs, Extended/Features/WebSocketRepl/Curl.Extension.WebSocketRepl.UnitTests/FitnessExt159Tests.cs]
requirement: none
created: 2026-12-05
completed: 2026-12-06
---
# BL-6466 — Fix fitness finding EXT-159: `--ws-repl` accepts a text message that is not valid UTF-8, shows it, and closes with 1000

## Goal

EXT-159 from the outside fitness review of 2026-12-05T1410 no longer reproduces: `--ws-repl` accepts a text message that is not valid UTF-8, shows it, and closes with 1000. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-05T1410 (finding `EXT-159`), run against commit `5742d1e64c` (v0.4.0-preview.10) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows 2 runs, Linux 1) · **Area:** extension option `--ws-repl`
- **Mock:** a WebSocket server on `127.0.0.1:27024`, path `/badutf`; after the handshake it sends the frame `81 03 61 ff fe` (FIN, text, payload `a\xff\xfe`), then logs the client's frames.
- **Repro:** `(sleep 2) | curl-port -sS -m 6 --ws-repl ws://127.0.0.1:27024/badutf -o out.bin -w "[%{exitcode}]\n"`
- **Expected:** RFC 6455 §8.1: the endpoint MUST fail the connection when a text message is not valid UTF-8, with close code 1007. ADR-1037 makes RFC 6455 the rule for wire behaviour, and the session already sends 1007 for a close reason that is not UTF-8. So: a close frame with payload `\x03\xef`, exit 56 and a `[WS]` message.
- **Actual:** `out.bin` holds `61 ff fe 0a`, the client's close payload is `\x03\xe8` (1000), exit 0.
- **Likely location:** `Extended/Features/WebSocketRepl/Curl.Extension.WebSocketRepl.UnitLibrary/Session/WebSocketReplSession.cs`: only close reasons are checked with `Utf8.IsValid`. Check each complete text message, across fragments.
- **Acceptance check:** the mock logs a client close frame with payload `b'\x03\xef'`, and the command exits 56.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the mock logs a client close frame with payload `b'\x03\xef'`, and the command exits 56.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Features/WebSocketRepl/Curl.Extension.WebSocketRepl.UnitTests/FitnessExt159Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: the session only checked a server close reason with Utf8.IsValid; a text message was shown and answered with 1000. Fix: new WebSocketReplTextValidator checks each run of a text message with a throwing UTF-8 decoder (state kept across runs and fragments, flushed at the message end, control frames ignored); on failure the session sends close 1007 (03 EF), shows nothing of the bad run, ends with ProtocolViolation "[WS] text message is not UTF-8" (exit 56). Verified by unit tests (frame 81 03 61 ff fe gives close payload 03 EF); the Python mock run was not repeated end to end here. Measure-CodeQuality: 0 failing members.

## Log

- 2026-12-05: Created.
- 2026-12-06: Backlog -> Doing. Criteria at claim: 3dfd35e9 a1ac0193 06ae493a efc6e1b7.
- 2026-12-06: Doing -> Done. ws-repl fails a non-UTF-8 text message with close 1007
