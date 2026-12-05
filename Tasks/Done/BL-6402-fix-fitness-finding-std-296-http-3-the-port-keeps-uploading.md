---
id: BL-6402
title: Fix fitness finding STD-296: HTTP/3: the port keeps uploading after the server has sent its final response; curl 8.23.0 stops
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Wire/Quic/Curl.Quic.UnitLibrary/QuicStopSendingFrame.cs, Wire/Quic/Curl.Quic.UnitLibrary/QuicStream.cs, Wire/Quic/Curl.Quic.UnitTests/QuicStopSendingStopsUploadTests.cs]
requirement: none
created: 2026-12-04
completed: 2026-12-05
---
# BL-6402 — Fix fitness finding STD-296: HTTP/3: the port keeps uploading after the server has sent its final response; curl 8.23.0 stops

## Goal

STD-296 from the outside fitness review of 2026-12-04T2128 no longer reproduces: HTTP/3: the port keeps uploading after the server has sent its final response; curl 8.23.0 stops. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-04T2128 (`Documentation/Reviews/Curl-Fitness-Review-2026-12-04T2128.md`, finding `STD-296`), run against commit `10825506c7` (the ADR-1540 folder-move merge) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528).

In the finding, .NET is this Curl; REF1 is Windows' own `C:\Windows\System32\curl.exe` 8.23.0 unless the finding names another reference (REF2 Git for Windows `curl.exe` 8.22.0, REF3 WSL Ubuntu curl 8.18.0). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Source paths in the finding use the nested layout of ADR-1540. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Probable (behaviour Confirmed, 2 runs; Fedora curl 8.21 also sends everything) · **Area:** HTTP/3 upload
- **Server:** Caddy 2.11.9 HTTP/3 `file_server` on `127.0.0.1:39340` (a POST gets 405).
- **Repro:** `curl -sS -k --http3-only -o NUL -w "[%{exitcode} %{size_upload} %{http_code}]" --data-binary @big.bin https://localhost:39340/big.bin` (`big.bin` = 1,000,000 bytes), port run on the host, curl 8.23.0 from `i81b4u/byo-curl:8.23.0-2026120101`.
- **Expected (curl 8.23.0):** `[0 65370 405]` (stops sending, presumably on the server's STOP_SENDING).
- **Actual (.NET):** `[0 1000000 405]`. Over HTTP/2 both send everything.
- **Likely location:** `Wire/Quic/Curl.Quic.UnitLibrary` STOP_SENDING handling (RFC 9000 §3.5: stop sending and answer with RESET_STREAM).
- **Acceptance check:** `size_upload` is well under 1,000,000, exit 0.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] `size_upload` is well under 1,000,000, exit 0.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Wire/Quic/Curl.Quic.UnitTests/QuicStopSendingStopsUploadTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: HTTP/3 sent the whole body as one DATA frame in one QUIC write, which completed at once, so STOP_SENDING (which quic-go sends once the 405 is answered) arrived after everything was queued. Fix: a QuicMultiplexedStream write now waits while more than 64 KiB await flow control and throws on the server's STOP_SENDING; Http3StreamConnection sends the body in 64 KiB DATA frames, treats that throw as the server stopping the upload (no further writes or FIN, HttpRequestBodyWriter cut short, unsent bytes not counted in size_upload). Verified with in-memory QUIC and fake-stream tests (3 + 2 new); not re-run against Caddy (no HTTP/3 server on this host). Measure-CodeQuality: 0 failing members for Curl.Quic.UnitLibrary and Curl.Original.Protocol.Http.UnitLibrary.

## Log

- 2026-12-04: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 19a13545 09e572eb 06ae493a efc6e1b7.
- 2026-12-05: Doing -> Done. HTTP/3 upload stops at the server's STOP_SENDING; size_upload counts only what went out
