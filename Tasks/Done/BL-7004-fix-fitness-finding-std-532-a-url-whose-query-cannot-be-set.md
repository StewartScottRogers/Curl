---
id: BL-7004
title: Fix fitness finding STD-532: A URL whose query cannot be set no longer stops the run, and exit 0 hides the error
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/CurlCommandRunner.cs, Hosts/Curl/Curl.Console/CurlCommandRunner.UrlChecks.cs, Hosts/Curl/Curl.Console/CurlCommandRunner.Upload.cs, Hosts/Curl/Curl.Console/CurlCommandRunner.FailureLines.cs, Hosts/Curl/Curl.Console/CurlCommandRunner.ParallelFirstBatch.cs, Hosts/Curl/Curl.Console/CurlCommandRunner.ParallelSkippedTransfers.cs, Hosts/Curl/Curl.Console/Internals.md, Hosts/Curl/Curl.Console.UnitTests/RejectedUrlEndsTheRunTests.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-7004 — Fix fitness finding STD-532: A URL whose query cannot be set no longer stops the run, and exit 0 hides the error

## Goal

Finding STD-532 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-532: A URL whose query cannot be set no longer stops the run, and exit 0 hides the error

- **Severity:** Medium. **Confidence:** Confirmed. **Area:** command line. **Platform:** both.
- **Set-up:** any HTTP server on P.
- **Repro 1:** `curl -sS -G -d a "http://a b/" http://127.0.0.1:P/e -o x -o y -w "[%{exitcode}]"`
- **Repro 2:** `curl -sS -T f "http://a b/" --next http://127.0.0.1:P/`
- **Expected:** no request sent, exit 3. Repro 1 prints `curl: (3) Could not parse the URL, failed to set query` and `[3]`. Repro 2 prints `curl: (3) URL using bad/illegal format or missing URL`.
- **Actual:** the error is printed, the second request is still sent, exit 0 (`[3][0]`). `--url-query a` does the same. With `-Z` the exit is 3 but the request is still sent. Without `-G`, `--url-query` or `-T`, both tools continue, which is correct.
- **Source:** `Hosts/Curl/Curl.Console/CurlCommandRunner.UrlChecks.cs`.
- **Acceptance:** both repros exit 3 and the server on P receives nothing.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-532's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Still reproduced. Cause: the query rejection and the `-T` URL failure were not in `RunEndingFailures`, and a `-Z` first batch did not check either. Both now end the run; measured on curl 8.23.0 Schannel and read in curl 8.24.0's `tool_operate.c` (no 8.24.0 binary here). `%{errormsg}` for a rejected query is now curl's generic URL text, as measured. No ADR: curl's behaviour, no decision. Pinned by `RejectedUrlEndsTheRunTests`.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 75a36f4e be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51206707894 passed on Windows, Linux and quality; macOS had no runner yet
