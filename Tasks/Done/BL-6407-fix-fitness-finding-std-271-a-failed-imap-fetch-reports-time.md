---
id: BL-6407
title: Fix fitness finding STD-271: a failed IMAP fetch reports `%{time_starttransfer}` 0
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapProtocolHandler.cs, Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitTests/ImapFailedFetchStarttransferTests.cs]
requirement: none
created: 2026-12-04
completed: 2026-12-05
---
# BL-6407 — Fix fitness finding STD-271: a failed IMAP fetch reports `%{time_starttransfer}` 0

## Goal

STD-271 from the outside fitness review of 2026-12-04T2128 no longer reproduces: a failed IMAP fetch reports `%{time_starttransfer}` 0. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-04T2128 (`Documentation/Reviews/Curl-Fitness-Review-2026-12-04T2128.md`, finding `STD-271`), run against commit `10825506c7` (the ADR-1540 folder-move merge) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528).

In the finding, .NET is this Curl; REF1 is Windows' own `C:\Windows\System32\curl.exe` 8.23.0 unless the finding names another reference (REF2 Git for Windows `curl.exe` 8.22.0, REF3 WSL Ubuntu curl 8.18.0). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Source paths in the finding use the nested layout of ADR-1540. Check that it still reproduces on the current branch first.

This finding keeps its earlier ID (PARTLY FIXED): the earlier task for it is Done, so this task is for what remains. The report's own account of what is already fixed is in the finding below.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows 2 runs; Linux the same) · **Area:** IMAP write-out timings
- **Now fixed:** STARTTLS appconnect and pretransfer after login for IMAP, POP3 and SMTP.
- **Server:** `dovecot/dovecot:2.4.5` with `-e USER_PASSWORD=pass` and the review workspace's `docker/dovecot24/zz-curlreview.conf`, IMAP on `127.0.0.1:39570`.
- **Repro:** `curl -sS -u alice:pass "imap://127.0.0.1:39570/INBOX/;UID=99" -o /dev/null -w "pre=%{time_pretransfer} start=%{time_starttransfer} [%{exitcode}]\n"`
- **Expected (REF1 8.23.0):** `pre=0.0141 start=0.0141 [78]` (start equals pre).
- **Actual (.NET):** `pre=0.0167 start=0.000000 [78]`.
- **Likely location:** `StampTimings` in `Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapProtocolHandler.cs`: on failure set starttransfer to the pretransfer stamp.
- **Acceptance check:** the repro prints `start` equal to `pre`, not 0.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the repro prints `start` equal to `pre`, not 0.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitTests/ImapFailedFetchStarttransferTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-04: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 57345edd 68cc2e51 06ae493a efc6e1b7.
- 2026-12-05: Measured curl 8.23.0 (C:\Windows\System32\curl.exe) against a PowerShell loopback IMAP mock, -u alice:pass imap://127.0.0.1:P/INBOX/;UID=99 -w pre/start/total: fetch answered with a tagged OK and no message gives exit 78 pre=0.018975 start=0.018975 total=0.018978; a refused login gives exit 67 pre=0.025390 start=0.025390 total=0.025394. Curl before: start=0 on both. After: ImapProtocolHandler.StampTimings stamps a failed transfer with starttransfer = pretransfer (pinned by ImapFailedFetchStarttransferTests, two tests). Imap UnitTests 577 passed; build -warnaserror clean; Measure-CodeQuality -Library Curl.Original.Protocol.Imap.UnitLibrary 0 failing members.
- 2026-12-05: Doing -> Done. A failed IMAP fetch now reports starttransfer equal to pretransfer
