---
id: BL-6981
title: Fix fitness finding STD-525: `-F` mail with `-H "Content-Type: ..."` or `-H "MIME-Version: ..."` is sent with duplicate, conflicting headers
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Core/Curl.Core.UnitLibrary/Multipart/MultipartFormBodyBuilder.cs]
requirement: none
created: 2026-12-21
completed:
---
# BL-6981 — Fix fitness finding STD-525: `-F` mail with `-H "Content-Type: ..."` or `-H "MIME-Version: ..."` is sent with duplicate, conflicting headers

## Goal

Finding STD-525 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-525: `-F` mail with `-H "Content-Type: ..."` or `-H "MIME-Version: ..."` is sent with duplicate, conflicting headers

- **Confidence:** Confirmed.
- **Severity:** High. **Area:** MIME mail, SMTP and IMAP APPEND. **Platform:** Windows, Linux.
- **Server:** any SMTP or IMAP server that logs the message.
- **Repro:** `curl --mail-from a@b --mail-rcpt c@d -H "Subject: x" -H "MIME-Version: 1.0" -H "Content-Type: multipart/related" -F "=hi;type=text/html" -F "=img;type=image/png" smtp://127.0.0.1:P/h`. The same with `imap://u:p@127.0.0.1:P/INBOX`.
- **Expected** (8.24.0 on Windows and Linux, and System32 8.23.0): one `Content-Type: multipart/related; boundary=...` and one `MIME-Version: 1.0`. The user's type replaces the default and gets the boundary, and the user's MIME-Version replaces curl's.
- **Actual:** `Content-Type: multipart/mixed; boundary=...`, `Mime-Version: 1.0`, `Subject: x`, `MIME-Version: 1.0`, then `Content-Type: multipart/related` with no boundary. Exit 0.
  - RFC 5322/2045 allow each header once. A mail reader that uses the last one cannot split the parts.
  - `multipart/alternative`, `multipart/mixed`, `text/plain`, `Content-Type:` (removal) and `MIME-Version:` (removal) are wrong too.
- **Source:** `Transfer/Core/Curl.Core.UnitLibrary/Multipart/MultipartFormBodyBuilder.cs`, `BuildBodyAsync`. It always writes both defaults and then appends every `-H` header.
- **Acceptance check:** the repro sends exactly one Content-Type (`multipart/related; boundary=...`) and one MIME-Version. `-H "Content-Type: multipart/alternative"` alone sends one Content-Type.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [ ] STD-525's acceptance check holds on the platforms it names.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-21: Created.
- 2026-12-21: Backlog -> Doing. Criteria at claim: 67e632e4 be179a8f 06ae493a c271975f efc6e1b7.
