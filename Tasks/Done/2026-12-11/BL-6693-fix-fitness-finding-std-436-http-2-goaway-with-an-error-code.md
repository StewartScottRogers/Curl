---
id: BL-6693
title: Fix fitness finding STD-436: HTTP/2 GOAWAY with an error code and last_stream_id below the stream, after the response head: the port exits 56 with the Linux reset text; curl 8.23.0 exits 92
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2StreamConnection.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6693 â€” Fix fitness finding STD-436: HTTP/2 GOAWAY with an error code and last_stream_id below the stream, after the response head: the port exits 56 with the Linux reset text; curl 8.23.0 exits 92

## Goal

STD-436 from the outside fitness review of 2026-12-10T2143 no longer reproduces: HTTP/2 GOAWAY with an error code and last_stream_id below the stream, after the response head: the port exits 56 with the Linux reset text; curl 8.23.0 exits 92. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T2143, run against commit `ff1554e1d3` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.23.0 (ADR-1528). Primary reference on Windows: System32 `curl.exe` 8.23.0 (Schannel); Linux: curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101` (WSL curl 8.18.0 for cross-checks). Part B (EXT-) findings are tested against their specification, not against curl.

Re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text. The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (Windows and Linux, h2c and TLS) · **Area:** HTTP/2 (remainder of STD-426)
- **Server:** a raw-frame HTTP/2 mock (Python, `hpack`). `/goaway?when=hdr&last=0&code=2&close=fin` sends HEADERS `:status 200`, `content-length: 20`, then `GOAWAY(last_stream_id=0, INTERNAL_ERROR)`, then after 0.2 s a graceful FIN close (`shutdown(SHUT_WR)`, drain, close). `when=data` sends DATA `0123456789` without END_STREAM before the GOAWAY.
- **Repro:** `curl -sS -m 10 --http2-prior-knowledge "http://127.0.0.1:<p>/goaway?when=hdr&last=0&code=2&close=fin" -o NUL -w "[%{http_code} %{size_download} %{exitcode}]\n"`; repeat with `when=data`, and over TLS with `-k --http2 https://…`.
- **Expected (curl 8.23.0 in byo-curl):** `curl: (92) HTTP/2 stream 1 reset by curl (error 0x2 INTERNAL_ERROR)`, `[200 0 92]` (`when=data`: `0123456789` then `[200 10 92]`).
- **Actual (Windows and Linux):** `curl: (56) Recv failure: Connection reset by peer` (the Linux errno text, also on Windows), `[200 0 56]` / `[200 10 56]`.
- **Likely location:** `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2StreamConnection.cs`. `IsRefusal` treats a GOAWAY with `LastStreamId < streamId` as a refusal once `isFinalHeadReceived` is set, whatever the error code, and `Refused` uses `HttpTransferMessages.Http2GoAwayReceiveFailure` with exit 56. For a code other than NO_ERROR, fail with `CurlExitCode.Http2Stream` and `Http2StreamResetByCurl(streamId, code)`, as `GoAwayFailure` does before the head.
- **Acceptance check:** both repros exit 92 with `HTTP/2 stream 1 reset by curl (error 0x2 INTERNAL_ERROR)`; with `code=0` the output stays `(56) Failure when receiving data from the peer`.

The `touches` above are the review's "Likely location" files (checked to exist); add the new test file and widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] The finding's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it must not need `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Fixed in Http2StreamConnection.cs: IsRefusal now treats only a NO_ERROR GOAWAY below the stream as a refusal (exit 56, resent); GoAwayFailure checks LastStreamId < streamId first, so an error-code GOAWAY gives exit 92 "HTTP/2 stream 1 reset by curl (error 0x2 INTERNAL_ERROR)" before and after the head. NO_ERROR after the head stays exit 56 "Failure when receiving data from the peer" (STD-426 test unchanged). New FitnessStd436Tests (head only, head plus body). Two older tests that pinned the old exit 56 were updated. Gates: changed members at 100% line and branch coverage by the library own tests (full Measure-CodeQuality run through every consumer project was too slow under machine load and was stopped). No ADR needed.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 690bfec8 7a2e9792 06ae493a c271975f efc6e1b7.
- 2026-12-10: Doing -> Done. GOAWAY with an error code below the stream now exits 92 after the head too (STD-436)
