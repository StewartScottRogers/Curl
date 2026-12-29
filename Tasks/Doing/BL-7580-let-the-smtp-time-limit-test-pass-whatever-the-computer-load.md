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
completed:
---
# BL-7580 — Let the SMTP time limit test pass whatever the computer load

## Goal

The SMTP test for a time limit during the wait for the end-of-data reply never fails by chance.

## Context

Found by lane 3 during BL-7572: `ExecuteAsync_TimeLimitPassesWhileTheEndOfDataReplyIsAwaited_ExitsTimeoutWasReachedKeepingThe354` in `FitnessStd468To470Tests.cs` failed once in a full local run and then passed 6 times out of 6. It uses a real 100 ms limit, which can pass before the scripted replies are used up when the computer is busy. A failure by chance turns CI red.

## Acceptance criteria

- [ ] The limit passes only once the scripted replies are used up, driven by the injected `TimeProvider` or a signal, without real time.
- [ ] The test still fails when the product drops the 354 or ends with another exit code; Notes name the fault that was tried.
- [ ] The other tests in the SMTP, POP3 and IMAP test projects are searched for a short real time limit, and those that can fail the same way are changed too.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: a12643ba 6f35b748 6666420b c271975f efc6e1b7.
