---
id: BL-7589
title: Find why the two-URL mail connection reuse test fails now and then
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Hosts/Curl/Curl.Console.UnitTests/ReusedStartTlsCertificateCheckTests.cs]
requirement: none
created: 2026-12-28
completed: 2026-12-29
---
# BL-7589 — Find why the two-URL mail connection reuse test fails now and then

## Goal

`RunAsync_TwoUrlsWithoutACheck_ReuseTheSecuredConnectionOnlyOverFtp` gives the same result on every run, and a fault in Curl behind it is fixed.

## Context

Its `smtp` case failed once on 2026-12-28 in a full local run by lane 3 (BL-7581), on a busy computer. It uses no proxy, passed 6 of 6 alone and passed in two later full runs. The cause is not known: it may be the test's stand-in server or a race in how Curl decides to reuse a connection.

## Acceptance criteria

- [x] The cause is named in Notes from a reproduced failure, or Notes give the number of runs under load that did not reproduce it.
- [x] When the cause is in Curl, it is fixed there and a unit test pins it; when it is in the test, the test no longer depends on timing and still fails if reuse is wrong.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Session lane 1, 2026-12-29. Not reproduced, so the cause of the one failure is unknown.

- Runs that did not reproduce it, with three busy processes beside them: the smtp case 1500 times in one process (every one exit 0, two control connections), then the whole `Curl.Console.UnitTests` project 5 times and one full fast run.
- Steps with no fixed order: the stand-in server's sides ran in unawaited tasks, so the test could read `CommandsOverTls` while a side still wrote it; `protectsData` passes between two of those tasks (`ftp` only); the client gives a `QUIT` reply 2 seconds, which changes neither exit code nor count.
- Reuse in Curl: `smtp` never pools an upgraded connection (`SmtpKeptConnection.TryKeep` takes only the pooled connection itself), so two URLs open two control connections whatever the timing. No wrong reuse found; no product code changed.
- Test fix: every run now waits for the server sides to end before the test reads what they saw, and a side that ends early puts its exception in the assertion message, which was swallowed before. A next failure names its cause.
- Shown: with a server side made to throw, the message carries that exception beside curl's `(56)` line; with the pool made never to reuse, the `ftp` row and both kept-connection tests fail.

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: d3c72133 6e047156 c271975f efc6e1b7.
- 2026-12-29: Doing -> Done. CI run 52473668018 passed
