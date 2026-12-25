---
id: BL-7364
title: Run the FTP active-mode accept tests on a clock that stands still
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitTests]
requirement: none
created: 2026-12-24
completed: 2026-12-24
---
# BL-7364 — Run the FTP active-mode accept tests on a clock that stands still

## Goal

Only the FTP tests about the accept timeout can ever reach it, however slow the computer is.

## Context

CI run 51715306773 (6ad44c73d6, windows-latest) failed on `ExecuteAsync_LateRefusalSizeUnknown_ReportsOnlyTheRememberedDirectory` [7 s], `FtpActiveAcceptVerboseTests.cs:68`: expected `Remembering we are in directory ""`, actual `Accept timeout occurred while waiting server connect`. The test sets `FtpAcceptTimeout` to 5 real seconds and gives the context no clock of its own.

## Acceptance criteria

- [x] Every FTP unit test that sets `FtpAcceptTimeout` and is not about the timeout runs on a clock that does not move.
- [x] The old test is shown to fail when the scripted reply comes after the limit, the new one to pass then and to fail when the behaviour it pins is broken.

## Notes

- 2026-12-24, session lane 7. Cause proved: with every scripted reply 6 s late (past the 5 s accept limit), the old `FtpActiveAcceptVerboseTests` fail 2 of 4, `ExecuteAsync_LateRefusalSizeUnknown_ReportsOnlyTheRememberedDirectory` with the CI text ("Accept timeout occurred while waiting server connect"). The limit ran on the system clock.
- Fix, tests only: the five FTP test classes that set `FtpAcceptTimeout` without being about the timeout give the context a `SteppingTimeProvider`, which does not move. With the same 6 s delay the class passes 4 of 4; with the remembered-directory line broken in `FtpSession` it fails 4 of 4. The other classes that set the limit already use a hand-moved clock.
- Commit 11e9179c6c. FTP UnitTests 1526 passed, 9 skipped, 0 failed after the rebase; format clean. No product code changed. No ADR.

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: b903c0c0 941ccc04.
- 2026-12-24: Doing -> Done. CI run 51731216700 passed
