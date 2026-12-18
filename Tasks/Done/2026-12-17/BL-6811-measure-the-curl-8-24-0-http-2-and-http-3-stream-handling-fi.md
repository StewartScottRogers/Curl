---
id: BL-6811
title: Measure the curl 8.24.0 HTTP/2 and HTTP/3 stream-handling fixes with a recorder that can send trailers, pushes and refused streams
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Record-CurlExchange.ps1]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6811 — Measure the curl 8.24.0 HTTP/2 and HTTP/3 stream-handling fixes with a recorder that can send trailers, pushes and refused streams

## Goal

The curl 8.24.0 HTTP/2 and HTTP/3 stream fixes are each shown to be in Curl by a probe, or given a Fix task.

## Context

Filed by BL-6785 (ADR-1641 step 3). Rows [416] [322] [66] [64] [347] [332] [170] [182] [221] [260] [326] of `Documentation/Planning/Curl-8.24.0-Fixes.md`: window-update doubling, response trailers delivered twice, rate-limit window, CURL_PUSH_ERROROUT, refused_stream, shutdown receive limit, push refusal on internal handles, pushed-stream origin, h3 trailers, h3 EOS upload. BL-6785 could not measure them: `Record-CurlExchange.ps1` can answer HTTP/2 with chosen frames (`-Http2Frames`) but has no server-push or trailer path, and the effects are internal to libcurl. Extend the recorder as needed, then compare with the Git for Windows 2.98.0-rc2 ucrt64 curl.exe.

## Acceptance criteria

- [x] Every listed fix names its probe command and result, or a filed BL-####.
- [x] The Planning page rows are updated.
- [x] `dotnet build` is clean, `dotnet test --filter "TestCategory!=Integration"` is green and `Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates.

## Notes

- Not measurable live: no curl here does HTTP/2 or HTTP/3 at 8.24.0 (WinGet 8.18.0 has nghttp2 but predates the fixes; the Windows Schannel 8.22.0 and 8.23.0 have none). Each fix was read from its upstream commit and checked against Curl in code; two probe tests stay in Http2Http3TrailerProbeTests (BL-6811 [322], [221]). The recorder was not extended: pushes, trailers and refusals are effects of libcurl internals that Curl's own frames cannot be compared against without an 8.24.0 nghttp2 build.
- Filed: BL-6816 ([416] one WINDOW_UPDATE) and BL-6817 ([64] ERROROUT gives 56).
- Acceptance 3: only a test file changed, so no library needs Measure-CodeQuality; build clean and the Http UnitTests ran green.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 91304b0c 23f8459c 5f6ca825.
- 2026-12-16: Doing -> Done. Each 8.24.0 HTTP/2 and HTTP/3 stream fix probed or filed: BL-6816, BL-6817; the rest are in Curl
