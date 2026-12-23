---
id: BL-7007
title: Fix fitness finding STD-534: An empty user (`-u :`) with Digest fails or answers where curl does not
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Security/Authentication/Curl.Authentication.UnitLibrary/DigestAuthenticator.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-7007 — Fix fitness finding STD-534: An empty user (`-u :`) with Digest fails or answers where curl does not

## Goal

Finding STD-534 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-534: An empty user (`-u :`) with Digest fails or answers where curl does not

- **Severity:** Medium on Windows, Low on Linux. **Confidence:** Confirmed. **Area:** auth. **Platform:** both.
- **Set-up:** server answers 401 with `WWW-Authenticate: Digest realm="r", nonce="n"` and a body.
- **Repro:** `curl -sS --digest -u : http://127.0.0.1:P/` (also `--anyauth`)
- **Expected:** one request, the 401 body printed, exit 0.
- **Actual, Windows:** no body, `curl: (67) Login denied`, exit 67. `--proxy-digest -U :` also gives 67, where curl gives 0, or 7 with `-p`.
- **Actual, Linux:** a second request with `Authorization: Digest username=""...`.
- **Source:** not located; Digest answer selection.
- **Acceptance:** one request, body printed, exit 0 on both platforms.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-534's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Fixed by session lane 7 in `fix(auth): BL-7007`. Reproduced against the 8.24.0 reference on 2026-12-22: `-u :` (and `-U :`) sends one request for Digest, anyauth and Basic, even for a SHA-256 challenge; `-u :pw` still gives 67 and `-u \:` still answers. Cause: `DigestAuthenticator` treated only a missing credential as none (Basic already did both). No ADR: it matches curl. Built curl.exe re-measured: all STD-534 command lines match, `--proxy-digest -p` exit 7 included. The Linux side is pinned by the unit test only (no Linux curl here).

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 020b1d15 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51268218236 passed on Windows, Linux and quality; macOS tests are skipped
