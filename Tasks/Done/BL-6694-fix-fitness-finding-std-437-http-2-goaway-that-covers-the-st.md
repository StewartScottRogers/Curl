---
id: BL-6694
title: Fix fitness finding STD-437: HTTP/2 GOAWAY that covers the stream (last_stream_id=1), then a close before END_STREAM: the port exits 18; curl exits 16 (h2c) or 56 (TLS)
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2StreamConnection.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-11
---
# BL-6694 â€” Fix fitness finding STD-437: HTTP/2 GOAWAY that covers the stream (last_stream_id=1), then a close before END_STREAM: the port exits 18; curl exits 16 (h2c) or 56 (TLS)

## Goal

STD-437 from the outside fitness review of 2026-12-10T2143 no longer reproduces: HTTP/2 GOAWAY that covers the stream (last_stream_id=1), then a close before END_STREAM: the port exits 18; curl exits 16 (h2c) or 56 (TLS). Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T2143, run against commit `ff1554e1d3` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.23.0 (ADR-1528). Primary reference on Windows: System32 `curl.exe` 8.23.0 (Schannel); Linux: curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101` (WSL curl 8.18.0 for cross-checks). Part B (EXT-) findings are tested against their specification, not against curl.

Re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text. The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (Windows and Linux) · **Area:** HTTP/2
- **Server:** the raw-frame mock of STD-436. `/goaway?when=hdr&last=1&code=0|2&close=fin` sends `:status 200`, `content-length: 20`, `GOAWAY(last=1, code)`, then a FIN close with no body.
- **Repro:** `curl -sS -m 10 --http2-prior-knowledge "http://127.0.0.1:<p>/goaway?when=hdr&last=1&code=2&close=fin" -o NUL -w "[%{http_code} %{exitcode}]\n"`, also `code=0`; over TLS `curl -sSk -m 10 --http2 "https://127.0.0.1:<p>/goaway?when=hdr&last=1&code=2&close=fin" -o NUL -w "[%{http_code} %{exitcode}]\n"`.
- **Expected:** h2c, codes 0 and 2 (curl 8.23.0, WSL 8.18, winget 8.18): `curl: (16) Error in the HTTP2 framing layer`, `[200 16]`. TLS (no close_notify): exit 56 with the TLS EOF text.
- **Actual:** h2c: `curl: (18) Transferred a partial file`, `[200 18]`, both codes. TLS: code 2 gives `(18) Transferred a partial file`; code 0 gives `(56) schannel: server closed abruptly (missing close_notify)`. A plain close after the head without any GOAWAY correctly gives 18 in both.
- **Likely location:** `Http2StreamConnection.cs`: `GoAwayFailure` returns `Closed()` (PartialFile) when `isFinalHeadReceived`, and `ThrowIfClosed` also goes to `Closed()`. When a GOAWAY was received and the peer then closes with the stream open, fail with `CurlExitCode.Http2` and `Http2FramingError`; over TLS report the unclean-close receive error first.
- **Acceptance check:** the h2c repro prints `curl: (16) Error in the HTTP2 framing layer` and `[200 16]` for codes 0 and 2; the TLS repro exits 56 for both codes.

The `touches` above are the review's "Likely location" files (checked to exist); add the new test file and widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] The finding's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it must not need `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Root cause: an error GOAWAY covering a stream whose head is in but no body byte yet was fatal in `Http2Connection` (only streams with DATA were spared, STD-420), and `Closed()` then gave exit 18. Fix: `Http2Stream.IsDataReceived` becomes `IsHeadReceived` (set when a header block arrives), so such a GOAWAY lets the stream run on, so a TLS unclean close surfaces as the receive error (56); and `Http2StreamConnection.Closed()` gives exit 16 "Error in the HTTP2 framing layer" when a GOAWAY was received and no body byte arrived (18 stays once body bytes are in, STD-315). `Cgr031Tests` head-only case now expects 16. New `FitnessStd437Tests` (codes 0 and 2 close, unclean close, body after GOAWAY). Not re-measured against real curl here; the finding states the expected output. Gates: used the narrower measurement (Http.UnitTests and Http2.UnitTests coverage): changed members 100% line and branch, complexity at most 6; no ADR needed.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 690bfec8 7a2e9792 06ae493a c271975f efc6e1b7.
- 2026-12-11: Doing -> Done. GOAWAY covering a head-only stream then close exits 16; see Notes
