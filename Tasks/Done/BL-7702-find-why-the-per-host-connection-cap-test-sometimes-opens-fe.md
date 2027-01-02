---
id: BL-7702
title: Find why the per-host connection cap test sometimes opens fewer connections than the cap
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitTests/MaxConnectionsPerHostReuseTests.cs]
requirement: none
created: 2027-01-01
completed: 2027-01-01
---
# BL-7702 — Find why the per-host connection cap test sometimes opens fewer connections than the cap

## Goal

`PerformAsync_FiftyTransfersToOneKeepAliveServer_OpensExactlyTheCapConnections` passes every run, or the engine defect behind a low count is fixed.

## Context

Measured 2027-01-01 on Windows (lane 3, BL-7698): in one full `Curl.Engine.UnitTests` run the cap 10 row accepted 8 connections; five reruns of the class passed. Not read: whether early transfers can finish and return connections before the later ones start, which would make the expected count timing-dependent.

## Acceptance criteria

- [x] The Notes say why fewer connections than the cap can be opened, and the test or the engine is changed so the row cannot fail that way.

## Notes

Cause: the test, not the engine. The server answered 20 ms (wall clock) after each request, and the count assumed no answer arrived before all the cap's transfers had connected. On a loaded machine an early transfer finishes and returns its connection first, and a later one reuses it instead of dialling, as libcurl's pool also does. Proved by setting the delay to 0: caps 5, 6, 8 and 10 then opened 1 connection. Fix: the server holds every answer until the cap's number of requests has arrived, so no clock is involved. No product code changed.

Verified: class 5/5 in ten runs; `Curl.Engine.UnitTests` fast tests 3932 passed, 7 skipped; `dotnet format --verify-no-changes` clean on the file. Committed locally, not pushed (release merge in progress).

Stopped 2027-01-01 at the factory's close. Its commits reached GitHub with the factory-close push and have not been through CI. Next: close it when a green CI run covers it (DarkFactory/SessionLanes/Handover.md).

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 791a93db.
- 2027-01-01: Doing -> Done. CI run 53177861323 passed
