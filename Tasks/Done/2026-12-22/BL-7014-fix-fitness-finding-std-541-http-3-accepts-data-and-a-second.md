---
id: BL-7014
title: Fix fitness finding STD-541: HTTP/3 accepts DATA and a second trailer section after trailers
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http3StreamConnection.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-7014 — Fix fitness finding STD-541: HTTP/3 accepts DATA and a second trailer section after trailers

## Goal

Finding STD-541 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-541: HTTP/3 accepts DATA and a second trailer section after trailers

- **Severity / confidence:** Medium / Confirmed. **Area:** HTTP/3. **Platform:** Windows and Linux.
- **Set-up:** aioquic mock on one request stream: HEADERS 200, DATA `ok\n`, HEADERS (trailers), DATA `more`, FIN.
- **Repro:** `curl -sSk -m 4 --http3-only -w "[%{http_code} %{exitcode}]\n" https://127.0.0.1:P/`
- **Expected:** `ok`, then `[200 56]`, stderr `curl: (56) ngtcp2_conn_writev_stream returned error: ERR_CALLBACK_FAILURE`.
- **Actual:** `ok`, `more[200 0]`, exit 0.
- **Also accepted with exit 0, where curl exits 56:** a second trailer section, and a 204 with `content-length: 3`.
- **Likely source:** `Http3StreamConnection.cs`, frame-order check.
- **Acceptance check:** all three cases exit 56.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-541's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- 2026-12-22: Fixed in `fix(http3): BL-7014`. Cause: `Http3StreamConnection` took `DATA` and more `HEADERS` after the trailers, and had no 204 `content-length` rule. All three cases now exit 56 with `ngtcp2_conn_writev_stream returned error: ERR_CALLBACK_FAILURE`, and a 204's `content-length: 0` is left out of the head. Measured with curl 8.24.0 (win64 mingw) and the built `curl.exe` using the new `Record-CurlExchange.ps1 -Http3Frames`; Linux is covered by the platform-neutral unit tests, not run there. Follow-ups: BL-7111 (204 over HTTP/2), BL-7110 (trailers of a failed response). No ADR: matches curl.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 506b23bc be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51206707894 passed on Windows, Linux and quality; macOS had no runner yet
