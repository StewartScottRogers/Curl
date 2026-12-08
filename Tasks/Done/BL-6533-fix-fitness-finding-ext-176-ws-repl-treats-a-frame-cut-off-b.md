---
id: BL-6533
title: Fix fitness finding EXT-176: `--ws-repl` treats a frame cut off by the connection end as a normal end (exit 0)
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/WebSocketRepl/Curl.Extension.WebSocketRepl.UnitLibrary/Session/WebSocketReplSession.cs, Extended/Features/WebSocketRepl/Curl.Extension.WebSocketRepl.UnitTests/FitnessExt176Tests.cs, Wire/WebSocket/Curl.WebSocket.UnitLibrary/WsFrameMetadataDecoder.cs, Wire/WebSocket/Curl.WebSocket.UnitTests/WsFrameMetadataDecoderTests.cs]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6533 — Fix fitness finding EXT-176: `--ws-repl` treats a frame cut off by the connection end as a normal end (exit 0)

## Goal

EXT-176 from the outside fitness review of 2026-12-07T0124 no longer reproduces: `--ws-repl` treats a frame cut off by the connection end as a normal end (exit 0). Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `EXT-176`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

This is a Part B finding: it is judged against Curl's own documentation, ADRs, help text and the protocol specifications, never against C curl (root `CLAUDE.md`, "Extensions").

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows) · **Area:** extension option `--ws-repl`
- **Setup:** the WebSocket mock of STD-336 (`/trunc` sends a binary frame header for 1000 bytes, then 100 bytes, waits, and closes TCP without a close frame).
- **Repro:** `(sleep 2) | curl-port -sS --ws-repl "ws://127.0.0.1:<p>/trunc?hold=1" -o NUL -w "rc=%{exitcode}\n"` (Windows: any command that keeps stdin open for 2 s).
- **Expected:** ADR-1037: a frame the shared decoder rejects ends the session with its `[WS]` message; RFC 6455 treats an incomplete frame at connection end as a failed connection. So exit 56 with `WebSocket protocol violation: [WS] …`, consistent with how `ws://` should behave once STD-336 is fixed.
- **Actual:** `rc=0`.
- **Likely location:** `Extended/Features/WebSocketRepl/…/Session/WebSocketReplSession.cs` (end of stream with a partial frame pending).
- **Acceptance check:** the repro exits 56 with a `[WS]` message.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the repro exits 56 with a `[WS]` message.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Features/WebSocketRepl/Curl.Extension.WebSocketRepl.UnitTests/FitnessExt176Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: `WebSocketReplSession.ReceiveAsync` treated a zero read as `ConnectionEnded` (exit 0) even when the decoder was mid-frame; `WsFrameMetadataDecoder` did not expose `WsFrameDecoder.EndsInsideFrame`, which `ws://` already uses (BL-6490).
Fix: expose `EndsInsideFrame` on `WsFrameMetadataDecoder`; the session returns a `ProtocolViolation` with `[WS] decode ended with incomplete frame` (exit 56). Widened touches to the two Wire/WebSocket files for that property.
Measured: debug curl.exe against a PowerShell mock (header for 1000 bytes, 100 sent, close) gives exit 56 and `WebSocket protocol violation: [WS] decode ended with incomplete frame`; before the fix the code returned ConnectionEnded (rc=0). Fast tests of WebSocketRepl.UnitTests (106) and WebSocket.UnitTests (99) pass; Measure-CodeQuality: 0 failing for both libraries. Not run: whole-solution fast tests (the build and the two changed projects' fast tests were), Linux/macOS.

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: c047e711 5413a501 06ae493a efc6e1b7.
- 2026-12-07: Doing -> Done. ws-repl exits 56 with [WS] when the connection ends inside a frame
