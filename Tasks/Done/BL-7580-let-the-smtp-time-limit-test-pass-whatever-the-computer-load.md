---
id: BL-7580
title: Let the SMTP time limit test pass whatever the computer load
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitTests]
requirement: none
created: 2026-12-28
completed: 2026-12-28
---
# BL-7580 — Let the SMTP time limit test pass whatever the computer load

## Goal

The SMTP test for a time limit during the wait for the end-of-data reply never fails by chance.

## Context

Found by lane 3 during BL-7572: `ExecuteAsync_TimeLimitPassesWhileTheEndOfDataReplyIsAwaited_ExitsTimeoutWasReachedKeepingThe354` in `FitnessStd468To470Tests.cs` failed once in a full local run and then passed 6 times out of 6. It uses a real 100 ms limit, which can pass before the scripted replies are used up when the computer is busy. A failure by chance turns CI red.

## Acceptance criteria

- [x] The limit passes only once the scripted replies are used up, driven by the injected `TimeProvider` or a signal, without real time.
- [x] The test still fails when the product drops the 354 or ends with another exit code; Notes name the fault that was tried.
- [x] The other tests in the SMTP, POP3 and IMAP test projects are searched for a short real time limit, and those that can fail the same way are changed too.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

The SMTP, POP3 and IMAP `ScriptedConnection` fakes now run `WhenItHangs` when a read starts to wait with the script used up; `-m` tests cancel there, and `--connect-timeout` tests advance a `HandAdvancedClock` there. Changed: SMTP STD-468 to 470 and STD-579 to 587, IMAP STD-468 and STD-579 to 587, POP3 STD-579 to 587. No library changed, so the gates are unaffected. Faults tried on the 354 test, both seen failing: a timeout reporting response code 0 instead of the kept 354, and the end-of-data wait letting the cancellation through instead of exit 28.

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: a12643ba 6f35b748 6666420b c271975f efc6e1b7.
- 2026-12-28: Doing -> Done. CI run 52453454490 passed
