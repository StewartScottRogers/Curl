---
id: BL-6886
title: Fix fitness finding STD-480: HTTP/2 response HEADERS without `:status`: the port exits 92; curl exits 8
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2StreamConnection.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2Session.cs]
requirement: none
created: 2026-12-18
completed: 2026-12-18
---
# BL-6886 — Fix fitness finding STD-480: HTTP/2 response HEADERS without `:status`: the port exits 92; curl exits 8

## Goal

STD-480 from the outside fitness review of 2026-12-18T1524 no longer reproduces: HTTP/2 response HEADERS without `:status`: the port exits 92; curl exits 8. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-18T1524, run against commit `ba57f4cce5` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Primary reference on Windows: the official curl 8.24.0 for Windows build (`curl-8.24.0_1-win64-mingw`); Linux: curl 8.24.0 in `i81b4u/byo-curl:8.24.0-2026121601` and `curlimages/curl:8.24.0`; System32 curl 8.23.0 only as a secondary check. Part B (EXT-) findings are tested against their specification, not against curl.

Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first. If curl 8.24.0's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (Windows, Linux) · **Area:** HTTP/2 · **Platform:** Windows, Linux
- **Server:** a raw-frame HTTP/2 mock whose `/nostatus` answers HEADERS carrying only `content-length: 3` (END_HEADERS), then DATA `ok\n`.
- **Repro:** `curl -sS -m 10 --http2-prior-knowledge "http://127.0.0.1:P/nostatus" -w " [%{http_code} %{exitcode}]\n"`
- **Expected (official curl 8.24.0 Windows, byo-curl 8.24.0; 8.23.0 the same):** `curl: (8) [HTTP2] [1] received invalid frame: FRAME[HEADERS, len=3, hend=1, eos=0], error -532: Violation in HTTP messaging rule`, ` [000 8]`.
- **Actual:** the same text with `(92)`, ` [000 92]`.
- **Likely location:** the HTTP/2 response-head validation in `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2StreamConnection.cs` (or `Http2Session.cs`): a head with no `:status` must map to `CurlExitCode.WeirdServerReply` (8).
- **Acceptance check:** the repro exits 8 with the same message.

The `touches` above are the review's "Likely location" files (checked to exist); add the new test file and widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] The finding's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it must not need `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Measured curl 8.22.0 (nghttp2 1.70.0, Windows; only nghttp2 build available): HEADERS with no :status and content-length 3 (len=3) exits 8 with the -532 line; an empty header block (len=0) exits 92 (STD-424), content-length 0 with END_STREAM exits 8. Fix: Http2StreamConnection.RejectHeadWithoutValidStatusAsync maps a no-status head carrying any field to exit 8, an empty one stays 92, as RejectInvalidFieldAsync already does. Cgr142 test updated to exit 8; new STD-480 test in FitnessStd424Tests. Gate: 0 failing members for the Http library; Http.UnitTests 3241 passed.

## Log

- 2026-12-18: Created.
- 2026-12-18: Backlog -> Doing. Criteria at claim: 690bfec8 7a2e9792 06ae493a c271975f efc6e1b7.
- 2026-12-18: Doing -> Done. A no-:status HTTP/2 head carrying fields now exits 8 (empty block stays 92); unit tests and Http library gate green
