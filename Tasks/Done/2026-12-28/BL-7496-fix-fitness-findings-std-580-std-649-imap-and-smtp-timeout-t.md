---
id: BL-7496
title: Fix fitness findings STD-580, STD-649: IMAP and SMTP timeout texts after a literal or the message data
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapSession.cs, Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpSession.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7496 — Fix fitness findings STD-580, STD-649: IMAP and SMTP timeout texts after a literal or the message data

## Goal

STD-580, STD-649 from the outside fitness review of 2026-12-27T1135 no longer reproduce: Curl behaves as each acceptance check states.

## Context

From the outside fitness review of 2026-12-27T1135 (https://github.com/StewartScottRogers/Surly/blob/5925683054e5d7a06298bad8788d767ca3562360/DockerServerTests/reports/Curl-Fitness-Review-2026-12-27T1135.md), run against commit `0de3079344` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Stewart asked for its findings to be filed and worked, as Surly's message of 2026-12-27 says. STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Schannel-only text was judged against Windows' own curl 8.23.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Conformance/Known-Upstream-Curl-Defects.md` instead (ADR-1611). EXT- findings are judged against their specification, not against curl.

Check first that it still reproduces on the current branch, which has fixes the reviewed build lacks. `P` and `U` stand for a free local port and a server's URL. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. Test only against servers on this computer.

The findings, verbatim:

### STD-580 [Low] (PARTLY FIXED): IMAP FETCH that stalls after the literal has a different timeout text

- Confidence: Confirmed
- Protocol/area: imap (Windows)
- Repro: an IMAP server that answers CAPABILITY, LOGIN and SELECT, and answers FETCH with `* 1 FETCH (BODY[] {3}\r\nabc` then stays silent. `curl -sS -m 2 "imap://u:p@127.0.0.1:P/INBOX/;MAILINDEX=1"`
- Expected (curl 8.24.0): `abc`, `curl: (28) Timeout was reached`, exit 28.
- Actual: `abc`, `curl: (28) Operation timed out after 2000 milliseconds with 3 out of 3 bytes received`, exit 28.
- Likely location: ImapSession.cs.
- Acceptance check: the stderr text matches.

### STD-649 [Low] (new): SMTP: an unrecognised line after the message data gives a different timeout text

- Confidence: Confirmed
- Protocol/area: smtp (Windows)
- Repro: an SMTP server that accepts EHLO, AUTH PLAIN, MAIL, RCPT and DATA, reads the message up to `.`, sends `junk\r\n` and nothing more. `curl -sS -m 3 -u u:p --mail-from a@b --mail-rcpt c@d -T mail.txt smtp://127.0.0.1:P/h`
- Expected (curl 8.24.0): `curl: (28) Timeout was reached`, exit 28.
- Actual: `curl: (28) Operation timed out after 3001 milliseconds with 0 bytes received`, exit 28.
- Likely location: the end-of-data wait in the SMTP handler.
- Acceptance check: the stderr text matches.

The `touches` above are the review's likely source files, or the nearest match where it named none; widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-580's acceptance check holds on the platforms it names.
- [x] STD-649's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

- 2026-12-27: STD-580 reproduced and fixed. Cause: once `-m` passed, the handler waited up to 2 s for the reply to
  `LOGOUT` and `MaxTimeWatchdog.EndingLimit` was also 2 s, so the watchdog gave the attempt up and wrote its own text.
  The limit is now 3 s. STD-649 matched curl 8.24.0 on a loopback server both when it answers `QUIT` and when it stays
  silent. Pinned by `EndingLimit_IsLongerThanTheEndOfSessionReplyWait`, beside the earlier STD-580 handler tests.
  GitHub lane run 52217952619 passed.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: d445bf88 198db052 1f86c427 722cb6df c271975f 5b435bc9.
- 2026-12-27: Doing -> Done. CI run 52222367028 passed
