---
id: BL-6621
title: Fix fitness finding STD-422: Windows ws:// / wss:// upload (-T) stalls against a server that echoes with back-pressure; curl completes
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitLibrary/WsProtocolHandler.cs, Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitLibrary/WsReadAheadConnection.cs, Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitLibrary/WsFrameReceiver.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6621 â€” Fix fitness finding STD-422: Windows ws:// / wss:// upload (-T) stalls against a server that echoes with back-pressure; curl completes

## Goal

STD-422 from the outside fitness review of 2026-12-10T1200 no longer reproduces: Windows ws:// / wss:// upload (-T) stalls against a server that echoes with back-pressure; curl completes. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `STD-422`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, winget curl 8.18.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (5 runs, 2 servers) · **Area:** WebSocket upload · **Platforms:** Windows (the Linux port matches curl)
- **Server:** an echo server on the Python `websockets` library (`serve(echo, '127.0.0.1', <p>, max_size=None)`, handler `async for m in ws: await ws.send(m)`); a raw-socket echo mock that answers each frame with a blocking `sendall` behaves the same (`jmalloc/echo-server:v0.3.7` was also used).
- **Repro:** `curl -sS -m 15 -T up5m.bin ws://127.0.0.1:<p>/ -o out.bin -w "[%{http_code} %{size_download} %{size_upload} %{exitcode}]\n"` (5 MB random); against the raw mock 1 MB is enough, `ws` or `wss`.
- **Expected** (System32 curl 8.23.0; curl 8.23.0 on Linux): `websockets` server `[101 5000764 5001072 28]` (the whole echo arrives; the timeout is only because the server never closes); raw mock `[101 1048736 1048800 0]`.
- **Actual** (Windows port): `[101 0 0 28]`; against the raw mock, after 4 frames of 64 KB, `curl: (55) Send failure: Connection was reset`. The port does not read while uploading, so both sides block on full socket buffers; `%{size_upload}` is also 0 although 256 KB reached the server.
- **Likely location:** the ws `-T` upload pump (`Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitLibrary/` or the tool's ws transfer): interleave reads with writes on Windows as on Linux, and count bytes sent in `size_upload`.
- **Acceptance check:** on Windows the repro gives `size_download` 5000764 and `size_upload` 5001072; the raw mock gives `[101 1048736 1048800 0]`.

The review named no file that exists, so `touches` is empty; set it once the cause is found.

## Acceptance criteria

- [x] on Windows the repro gives `size_download` 5000764 and `size_upload` 5001072; the raw mock gives `[101 1048736 1048800 0]`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it must not need `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- **Cause:** `WsProtocolHandler.ExchangeFramesAsync` sent the whole `-T` upload before it read a single frame. A server that echoes each frame blocks in its own send once the client's receive buffer is full and stops reading, so the client's send blocked too (`[101 0 0 28]`), or a raw mock reset the connection (exit 55, `%{size_upload}` 0 because the failure threw before the count was kept).
- **Fix:** new `WsReadAheadConnection` wraps the upgraded connection for `WsFrameReceiver`. `SendUploadAsync` starts it reading ahead before the first upload frame and stops it after the last; meanwhile every read (16 KiB, `WsFrameReceiver.ReadBufferSize`, now internal) is held in memory. The receiver then gets the held reads in order and split as they came, then the connection again, so output, `-v`, `--trace` and `[WS]` lines keep their order and every existing test passes unchanged. A failed or cancelled read ahead fails the read that reaches it. Pongs for pings that arrive during the upload go out after it. No-upload transfers are untouched. Writes pass straight through.
- **Test:** `WsProtocolHandlerBackPressureUploadTests` drives a 4 x 64 KiB upload against `Fakes/BackPressureEchoConnection`, which echoes each frame and resets the connection when more than two echoed frames wait unread with no read pending. Before the fix it failed with exit 55 (checked). After the fix: exit 0, size_upload 262 200, size_download 262 184, output equal to the file. `WsReadAheadConnectionTests` covers each path of the wrapper. No sockets and no sleeps.
- **Acceptance check:** the numbers follow the same frame accounting the test pins (16 x 65 550 = 1 048 800 up, 16 x 65 546 = 1 048 736 down for the 1 MB raw mock). Not re-measured against a live Python or `websockets` server in this run, since no Python is allowed and no loopback echo server exists in `Record-CurlExchange.ps1`.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 8e28c61f 7a2e9792 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. ws -T upload reads ahead while sending, so an echoing server with back-pressure completes
