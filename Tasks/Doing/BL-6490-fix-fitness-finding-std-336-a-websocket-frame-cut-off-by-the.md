---
id: BL-6490
title: Fix fitness finding STD-336: a WebSocket frame cut off by the connection end is reported as success (exit 0); curl 8.23.0 exits 56
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitLibrary/WsFrameReceiver.cs, Wire/WebSocket/Curl.WebSocket.UnitLibrary/WsFrameDecoder.cs, Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitTests/FitnessStd336Tests.cs]
requirement: none
created: 2026-12-07
completed:
---
# BL-6490 — Fix fitness finding STD-336: a WebSocket frame cut off by the connection end is reported as success (exit 0); curl 8.23.0 exits 56

## Goal

STD-336 from the outside fitness review of 2026-12-07T0124 no longer reproduces: a WebSocket frame cut off by the connection end is reported as success (exit 0); curl 8.23.0 exits 56. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `STD-336`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (Windows 3 runs, Linux 1) · **Area:** ws/wss · **Flag:** silent wrong operation (a truncated message reported as success)
- **Mock:** a raw RFC 6455 server answering the upgrade with 101 and the correct `Sec-WebSocket-Accept`. `/trunc` then sends `82 7e 03 e8` (binary frame, length 1000) followed by only 100 bytes of `t`, waits 1 s and closes the TCP connection without a close frame. `/huge` sends a header claiming 2^40 bytes and closes. `/trunctext` is the same as `/trunc` with a text frame.
- **Repro:** `curl-port -sS "ws://127.0.0.1:<p>/trunc?hold=1" -o o.bin -w "%{exitcode}\n"`; the same for `/huge` and `/trunctext`.
- **Expected (System32 curl 8.23.0, and curl 8.23.0 in byo-curl):** `curl: (56) [WS] decode ended with incomplete frame`, exit 56, for all three. (curl 8.18 exits 0; this is 8.23 behaviour.)
- **Actual:** exit 0 and no message, on both builds.
- **Likely location:** `Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitLibrary/WsFrameReceiver.cs`, the end-of-stream handling when `Wire/WebSocket/.../WsFrameDecoder.cs` still holds a partial frame.
- **Acceptance check:** all three paths exit 56 with `[WS] decode ended with incomplete frame`, on Windows and Linux.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [ ] all three paths exit 56 with `[WS] decode ended with incomplete frame`, on Windows and Linux.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitTests/FitnessStd336Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 7a5dccd7 6cd8c862 06ae493a efc6e1b7.
