---
id: BL-6887
title: Fix fitness finding STD-481: HTTP/2 DATA on a stream before any HEADERS: the port exits 92 with a stream error; curl exits 16 with a connection PROTOCOL_ERROR
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2StreamConnection.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2Session.cs]
requirement: none
created: 2026-12-18
completed: 2026-12-18
---
# BL-6887 — Fix fitness finding STD-481: HTTP/2 DATA on a stream before any HEADERS: the port exits 92 with a stream error; curl exits 16 with a connection PROTOCOL_ERROR

## Goal

STD-481 from the outside fitness review of 2026-12-18T1524 no longer reproduces: HTTP/2 DATA on a stream before any HEADERS: the port exits 92 with a stream error; curl exits 16 with a connection PROTOCOL_ERROR. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-18T1524, run against commit `ba57f4cce5` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Primary reference on Windows: the official curl 8.24.0 for Windows build (`curl-8.24.0_1-win64-mingw`); Linux: curl 8.24.0 in `i81b4u/byo-curl:8.24.0-2026121601` and `curlimages/curl:8.24.0`; System32 curl 8.23.0 only as a secondary check. Part B (EXT-) findings are tested against their specification, not against curl.

Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first. If curl 8.24.0's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (Windows, Linux) · **Area:** HTTP/2 · **Platform:** Windows, Linux
- **Server:** a raw-frame HTTP/2 mock whose `/datafirst` answers with `DATA(stream 1, "abc", END_STREAM)` and no HEADERS.
- **Repro:** `curl -sS -m 10 --http2-prior-knowledge "http://127.0.0.1:P/datafirst" -w " [%{http_code} %{exitcode}]\n"`
- **Expected (official curl 8.24.0 Windows, byo-curl 8.24.0; 8.23.0 the same):** `curl: (16) nghttp2 shuts down connection with error 1: PROTOCOL_ERROR`, ` [000 16]`.
- **Actual:** `curl: (92) [HTTP2] [1] received invalid frame: FRAME[DATA, len=3, eos=1, padlen=0], error -505: Protocol error`, ` [000 92]`.
- **Likely location:** the HTTP/2 frame dispatcher (`Http2Session.cs` / `Http2StreamConnection.cs` in `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/`): nghttp2 treats DATA on a stream still awaiting its response head as a connection error (GOAWAY PROTOCOL_ERROR), not a stream error.
- **Acceptance check:** the repro exits 16 with `nghttp2 shuts down connection with error 1: PROTOCOL_ERROR`.

The `touches` above are the review's "Likely location" files (checked to exist); add the new test file and widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] The finding's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it must not need `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Re-measured with curl 8.24.0 (curlimages/curl:8.24.0, Record-CurlExchange -Http2Origin prior-knowledge -Http2Frames 'D! abc'): exit 16 "nghttp2 shuts down connection with error 1: PROTOCOL_ERROR", GOAWAY last stream 0 error 1 debug "DATA: stream not opened". DATA after a 103 head still resets the stream (exit 92, RST_STREAM). Fix: Http2StreamConnection tracks isAnyHeadReceived; DATA before any head calls Http2Session.ShutDownForDataOnUnopenedStreamAsync. Tests: Std481Tests (3) and the updated handler test. Measure-CodeQuality on Curl.Original.Protocol.Http.UnitLibrary: 0 failing members; fast tests 3244 passed.

## Log

- 2026-12-18: Created.
- 2026-12-18: Backlog -> Doing. Criteria at claim: 690bfec8 7a2e9792 06ae493a c271975f efc6e1b7.
- 2026-12-18: Doing -> Done. STD-481 fixed: DATA before any HEADERS shuts the connection down, exit 16
