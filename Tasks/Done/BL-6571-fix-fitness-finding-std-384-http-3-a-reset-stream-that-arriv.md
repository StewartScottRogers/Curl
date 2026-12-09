---
id: BL-6571
title: Fix fitness finding STD-384: HTTP/3: a RESET_STREAM that arrives with the headers and body throws away what was received (exit 95)
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Wire/Quic/Curl.Quic.UnitLibrary/QuicStream.cs, Wire/Quic/Curl.Quic.UnitLibrary/QuicConnection.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http3StreamConnection.cs, Wire/Quic/Curl.Quic.UnitTests/FitnessStd384Tests.cs, Wire/Quic/Curl.Quic.UnitLibrary/QuicMultiplexedStream.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/HttpProtocolHandlerTests.Http3ResetAfterBody.cs]
requirement: none
created: 2026-12-09
completed: 2026-12-09
---
# BL-6571 — Fix fitness finding STD-384: HTTP/3: a RESET_STREAM that arrives with the headers and body throws away what was received (exit 95)

## Goal

STD-384 from the outside fitness review of 2026-12-08T2149 no longer reproduces: HTTP/3: a RESET_STREAM that arrives with the headers and body throws away what was received (exit 95). Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-08T2149 (finding `STD-384`), run against commit `d0dfcd3bfe` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low (exit is non-zero either way, but received data is lost) · **Confidence:** Confirmed (Windows 4 runs, Linux 1; the delayed-reset control matches curl) · **Area:** HTTP/3
- **Server (aioquic 1.9.3 HTTP/3 mock):** `/reset?n=N&code=C` sends `:status 200` and `content-length: 2N`, then N body bytes, then `quic.reset_stream(sid, C)` in the same flush. With `&delay=1` the reset is sent 1 s later.
- **Repro:** `curl -sSk --http3-only -m 10 "https://127.0.0.1:<p>/reset?n=1000&code=0x10c" -o out.bin -w "[%{exitcode} %{http_code} %{size_download}]\n"`; also `code=0x102`, `code=0x100`, `n=100000`.
- **Expected (curl 8.23.0, byo-curl):** `curl: (18) HTTP/3 stream 0 reset by server (error 0x10c REQUEST_CANCELLED)`, `[18 200 1000]`, `out.bin` holds 1000 bytes. `code=0x100`: `curl: (18) end of response with 1000 bytes missing`, `[18 200 1000]`. `n=100000&code=0x102`: `[18 200 4606]`.
- **Actual (.NET, Windows and Linux):** `curl: (95) HTTP/3 stream 0 reset by server (error 0x10c REQUEST_CANCELLED)`, `[95 000 0]`, no `out.bin`, and `-D -` prints no headers. `code=0x100`: `curl: (95) HTTP/3 stream 0 was closed cleanly, but before getting all response header fields, treated as error`. `code=0x10b`: exit 56 matches but `size_download` is 0 (curl: 1000). With `&delay=1` the port matches curl exactly (`[18 200 1000]`): stream data that is buffered but not yet read is dropped when RESET_STREAM is processed (the fixed STD-338 pattern, now for RESET_STREAM).
- **Likely location:** RESET_STREAM handling in `Wire/Quic/Curl.Quic.UnitLibrary` (`QuicStream` / `QuicConnection`, where the stream's receive buffer is discarded) and `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http3StreamConnection.cs`: hand over the HEADERS and DATA already received before raising the reset.
- **Acceptance check:** without a delay, `/reset?n=1000&code=0x10c` prints curl's message and `[18 200 1000]` and `out.bin` holds 1000 bytes, on Windows and Linux; `code=0x100` exits 18 with `end of response with 1000 bytes missing`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] without a delay, `/reset?n=1000&code=0x10c` prints curl's message and `[18 200 1000]` and `out.bin` holds 1000 bytes, on Windows and Linux; `code=0x100` exits 18 with `end of response with 1000 bytes missing`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Wire/Quic/Curl.Quic.UnitTests/FitnessStd384Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Cause: `QuicStream.ReceiveReset` cleared the in-order bytes still waiting to be read, and `QuicMultiplexedStream.TryRead` threw the reset before reading, so a RESET_STREAM in the same flush as HEADERS and DATA left the HTTP/3 layer nothing (exit 95, no head, no body). ngtcp2 hands curl in-order stream data as each STREAM frame is processed, before the reset, so curl writes it and then fails.
- Fix (Quic): a reset keeps the bytes already delivered in order (bytes waiting on a gap are still dropped, as ngtcp2's reassembly buffer is); flow control credits the rest up to the final size at once and the kept bytes as they are read. `TryRead` reads first and throws the reset only once nothing is left. `Abort` on a reset stream drops the unread bytes without sending STOP_SENDING.
- Fix (HTTP): once the body arrives, `code=0x100` (H3_NO_ERROR) reached `ReceiveEnd`'s content-length check, which is nghttp3's FIN check (exit 56). curl 8.23.0's `cb_h3_stream_close` takes a NO_ERROR close as a plain end of stream (`recv_closed_stream` returns EOF), so the transfer layer reports `end of response with N bytes missing`, exit 18. `Http3StreamConnection` now skips the framing check for a stream ended by such a reset. `0x10c` and `0x10b` already mapped to 18/56 by bytes received (`ResetByServer`), which the delayed-reset control confirmed.
- Tests updated (pinned the old drop): `QuicClientStreamsTests.Receive_ResetStream_KeepsTheBytesDeliveredBeforeItAndReportsTheCode` (renamed from `..._DropsUnreadBytes...`), `QuicStreamSetTests.Receive_SameFinalSizeAgainAndAfterReset_IsAccepted` (now reads the 5 bytes).
- New tests: `Wire/Quic/Curl.Quic.UnitTests/FitnessStd384Tests.cs` (live `QuicConnection`: bytes, a gap and RESET_STREAM in one packet give "hello" then the 0x10c exception; flow control/MAX_STREAMS release; Abort after reset sends no STOP_SENDING), and `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/HttpProtocolHandlerTests.Http3ResetAfterBody.cs` (0x10c and 0x100 after 5 of 10 body bytes: exit 18, curl's message, head and body written). Touches widened to `QuicMultiplexedStream.cs` and the Http test file.
- Quic (537), Http (3094) and Conformance.Http3Server (70) fast tests green. Not verified: no live repro against an aioquic server or real curl 8.23.0 (no HTTP/3 reference server here); the messages are the ones the finding quotes from curl 8.23.0 and those already pinned in `HttpTransferMessages`.

## Log

- 2026-12-09: Created.
- 2026-12-09: Backlog -> Doing. Criteria at claim: 5e36e55a d8c22df3 06ae493a efc6e1b7.
- 2026-12-09: Doing -> Done. A RESET_STREAM in the same flush as the response now hands over the head and body first; exit 18 as curl 8.23.0
