---
id: BL-6884
title: Fix fitness finding STD-477: WebSocket: a server CLOSE frame does not end the transfer; the port waits for the TCP close and exits 28 (or 56), where curl 8.24.0 exits 0
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitLibrary/WsFrameReceiver.cs]
requirement: none
created: 2026-12-18
completed: 2026-12-18
---
#  — Fix fitness finding STD-477: WebSocket: a server CLOSE frame does not end the transfer; the port waits for the TCP close and exits 28 (or 56), where curl 8.24.0 exits 0

## Goal

STD-477 from the outside fitness review of 2026-12-18T1524 no longer reproduces: WebSocket: a server CLOSE frame does not end the transfer; the port waits for the TCP close and exits 28 (or 56), where curl 8.24.0 exits 0. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-18T1524, run against commit `ba57f4cce5` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Primary reference on Windows: the official curl 8.24.0 for Windows build (`curl-8.24.0_1-win64-mingw`); Linux: curl 8.24.0 in `i81b4u/byo-curl:8.24.0-2026121601` and `curlimages/curl:8.24.0`; System32 curl 8.23.0 only as a secondary check. Part B (EXT-) findings are tested against their specification, not against curl.

Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first. If curl 8.24.0's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (Windows ws ×3, wss ×1; Linux ×2) · **Area:** ws/wss · **Platform:** Windows, Linux
- **Server:** a raw-socket WebSocket mock. `/greet?code=N&reason=because` sends the 101, a TEXT frame `hello`, and after 0.2 s a CLOSE frame (code N, the reason); it then blocks reading the client's next frame and keeps TCP open. `/splitclose` sends `msg`, then a CLOSE frame split over two TCP writes 0.5 s apart. `/frag` sends a fragmented message with a PING in the middle, then CLOSE; it never reads the client's PONG and closes the socket 0.3 s later.
- **Repro:**
  - `curl -sS -m 8 "ws://127.0.0.1:P/greet?code=1000&reason=because" -o NUL -w "[%{http_code} %{exitcode}]\n"` (`-o /dev/null` on Linux); also codes 1001, 1008 and 4000, `wss://` with `-k`, and with `-X POST`, `-d hi` or `--http2`.
  - `curl -sS -m 8 "ws://127.0.0.1:P/splitclose"`
  - `curl -sS -m 8 "ws://127.0.0.1:P/frag"`
- **Expected (official curl 8.24.0 Windows and byo-curl 8.24.0):** `[101 0]` within about 0.3 s; `-v` ends with `* shutting down connection #0` (curl closes TCP on the CLOSE frame without sending a CLOSE back). `/frag` writes `part1-part2-end…`, exit 0. System32 curl 8.23.0 still waits like the port: this is the 8.24.0 change "ws: set seen_close only after the whole CLOSE frame".
- **Actual:** `curl: (28) Operation timed out after 8010 milliseconds with 18 bytes received`, `[101 28]`, for every close code, over ws and wss, on both platforms. `/frag` exits 56 (`Recv failure: Connection was reset`; Linux `Connection reset by peer`). A server that waits for the client's CLOSE, as RFC 6455 allows, hangs every port transfer until `-m`.
- **Likely location:** `Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitLibrary/WsFrameReceiver.cs`; its remarks say "Measured against curl 8.21.0 (BL-581): a close frame is neither answered nor the end, so reading goes on until the connection closes". End the transfer with success once a whole CLOSE frame has arrived.
- **Acceptance check:** the `/greet?code=1000` repro prints `[101 0]` in under 1 s on Windows and Linux; `/frag` and `/splitclose` exit 0.

The `touches` above are the review's "Likely location" files (checked to exist); add the new test file and widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] The finding's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it must not need `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Root cause: WsFrameReceiver read until TCP EOF. curl 8.24.0 stops receiving once a whole CLOSE frame is decoded (seen_close, checked in lib/ws.c ws_cw_write; 8.23.0 and 8.18.0 still wait, measured here: [101 28] against a mock that keeps TCP open). Fix: WsFrameDecoder.HasSeenClose (set only when the whole frame is in, so a split close waits) and the receive loop ends on it; no empty final read is reported. Measured against the 8.24.0 source, not a 8.24.0 binary (none on this host).

- 2026-12-18: body replaced with STD-477's verbatim finding; the filer had pasted STD-478's (BL-6895).

## Log

- 2026-12-18: Created.
- 2026-12-18: Backlog -> Doing. Criteria at claim: 690bfec8 7a2e9792 06ae493a c271975f efc6e1b7.
- 2026-12-18: Doing -> Done. Receiver stops at a whole CLOSE frame as curl 8.24.0 does; tests and gates green
