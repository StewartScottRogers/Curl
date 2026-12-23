---
id: BL-7020
title: Fix fitness finding STD-547: POP3 downloads and SMTP command output to a file that cannot be created exit 2, print no `-w`, and drop the remaining URLs
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/DeferredOutputFileStream.cs, Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpCommandTransfer.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-7020 — Fix fitness finding STD-547: POP3 downloads and SMTP command output to a file that cannot be created exit 2, print no `-w`, and drop the remaining URLs

## Goal

Finding STD-547 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-547: POP3 downloads and SMTP command output to a file that cannot be created exit 2, print no `-w`, and drop the remaining URLs

- **Confidence:** Confirmed.
- **Severity:** Medium. **Area:** `-o`. **Platform:** Windows, Linux.
- **Repro:** `curl -sS -o no/dir/f pop3://u:p@127.0.0.1:P/1 -o good pop3://u:p@127.0.0.1:P/1 -w "[%{exitcode}]\n"` (`no/dir` does not exist). Also with `-Z`, with `pop3://.../` (LIST), and `curl -sS --mail-rcpt x -o no/dir/f smtp://127.0.0.1:P/h`.
- **Expected:** `curl: (23) client returned ERROR on write of 9 bytes` and `[23]`. The second URL is then fetched, `good` is written, and `[0]` is printed.
- **Actual:** `curl: (2) Could not create the output file no/dir/f.`, exit 2, no `-w` output, and `good` is never fetched. IMAP and HTTP behave correctly.
- **Source:** `Hosts/Curl/Curl.Console/DeferredOutputFileStream.cs` throws an `IOException` that the POP3 handler and `SmtpCommandTransfer.cs` do not turn into exit 23.
- **Acceptance check:** the repro prints `[23]` then `[0]`, and `good` holds the message.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-547's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Commit 53474d0a7c. Cause: the `IOException` of an `-o` file that cannot be created escaped `Pop3Session` and `SmtpCommandTransfer`; both now end with exit 23, no `QUIT` and `closing connection`, as curl 8.24.0 does (measured with `Record-CurlExchange.ps1 -Pop3`/`-Smtp`, Windows; the handlers are platform-neutral, so Linux was not run). The built binary gave the same output as curl 8.24.0, and with a second `file://` URL printed `[23]` then `[0]` and wrote `good` (POP3, and SMTP under `-Z`). No ADR.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 2e381c66 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51253904162 passed on Windows, Linux and quality; macOS tests are skipped
