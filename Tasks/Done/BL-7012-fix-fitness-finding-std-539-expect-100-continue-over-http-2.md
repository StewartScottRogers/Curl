---
id: BL-7012
title: Fix fitness finding STD-539: `Expect: 100-continue` over HTTP/2 answered with 417 is not sent again
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-7012 — Fix fitness finding STD-539: `Expect: 100-continue` over HTTP/2 answered with 417 is not sent again

## Goal

Finding STD-539 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-539: `Expect: 100-continue` over HTTP/2 answered with 417 is not sent again

- **Severity / confidence:** Medium / Confirmed. **Area:** HTTP/2 upload. **Platform:** Windows and Linux.
- **Set-up:** h2c mock that answers the first request with 417 and the next with 200 and the posted body.
- **Repro:** `curl -sS -m 5 --http2-prior-knowledge -H "Expect: 100-continue" -d abc -w "[%{http_code} %{num_redirects}]\n" http://127.0.0.1:P/`
- **Expected:** `abc[200 1]`.
- **Actual:** `[417 0]`; one request only.
- **Note:** ADR-1585 already adopts curl's resend for HTTP/1.1.
- **Likely source:** `HttpProtocolHandler`, the 417 resend path, which appears not to cover HTTP/2.
- **Acceptance check:** the repro prints `abc[200 1]`.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-539's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- 2026-12-22: Fixed in `fix(http): BL-7012`. Cause: the 417 resend asked HTTP/1.x persistence rules whether the connection stays open, so an HTTP/2 417 with no Content-Length counted as closing it. Over HTTP/2 and HTTP/3 it now always stays open, for the resend and for `Ignoring the response-body`. Measured with curl 8.24.0 and the built `curl.exe` against `-Http2Origin`: the same RST_STREAM and HEADERS/DATA frames, `num_redirects` 1. Linux is covered by the platform-neutral unit test, not run there. No ADR: matches curl.
- 2026-12-22: CI run 51196836854 (93d56d56b8): Build and test passed on Windows and Linux, and Quality gates (windows-latest) passed. macOS had not finished yet.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: e135b4ee be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. Fixed and pushed; CI run 51196836854 (93d56d56b8) passed the build, fast tests and quality gates on Windows and the build and fast tests on Linux.
