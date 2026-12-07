---
id: BL-6544
title: Size a multi handle's idle connection cache as libcurl 8.23.0 does when CURLMOPT_MAXCONNECTS is 0
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitLibrary/ManagedMultiTransfer.cs, Transfer/Engine/Curl.Engine.UnitLibrary/ManagedMultiTransfer.Waiting.cs, Transfer/Engine/Curl.Engine.UnitTests]
requirement: none
created: 2026-12-07
completed:
---
# BL-6544 — Size a multi handle's idle connection cache as libcurl 8.23.0 does when CURLMOPT_MAXCONNECTS is 0

## Goal

With `CURLMOPT_MAXCONNECTS` 0, a multi handle bounds its idle connections exactly as libcurl 8.23.0 does.

## Context

Found by BL-6543 (2026-12-07). The engine sizes `CURLMOPT_MAXCONNECTS` 0 as 4 times the added transfers (`CloseIdleConnectionsBeyondMaxConnects`, and `MultiOptions` documents it so). libcurl 8.23.0 (tag `curl-8_23_0`) instead uses `attached * 2` with a one-second minimum idle age before an idle connection may be closed for the limit (`lib/conncache.c:725-728`, in `cpool_conn_now_idle` at lines 706-750); a set `multi->maxconnects` is used as is (`lib/multi.c:3365-3369`). Check the 4x figure's origin (an older curl, or a misreading) before changing it.

## Acceptance criteria

- [ ] With `CURLMOPT_MAXCONNECTS` 0, the limit is twice the attached transfers and an idle connection younger than one second is not closed for the limit, as 8.23.0's `cpool_conn_now_idle`; Notes cite the source lines.
- [ ] `MultiOptions`' and `Libcurl`'s doc comments for the option say the same.
- [ ] A focused unit test in `Transfer/Engine/Curl.Engine.UnitTests` (`MultiIdleConnectionLimitTests.cs`) pins both the limit and the minimum age with an injected `TimeProvider`.
- [ ] Every new test is platform-neutral (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean, `dotnet test --filter "TestCategory!=Integration"` is green for the changed projects, and `Measure-CodeQuality.ps1 -Library <name>` lists no failing member for each changed library.

## Notes
## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 18ff7ef4 a2d1e160 b078a860 b3e3210a 77c66be0.
