---
id: BL-6544
title: Size a multi handle's idle connection cache as libcurl 8.23.0 does when CURLMOPT_MAXCONNECTS is 0
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitLibrary/ManagedMultiTransfer.cs, Transfer/Engine/Curl.Engine.UnitLibrary/ManagedMultiTransfer.Waiting.cs, Transfer/Engine/Curl.Engine.UnitTests, Transfer/Networking/Curl.Networking.UnitLibrary/ConnectionCache.cs, Transfer/Networking/Curl.Networking.UnitTests/ConnectionCacheTests.cs]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6544 — Size a multi handle's idle connection cache as libcurl 8.23.0 does when CURLMOPT_MAXCONNECTS is 0

## Goal

With `CURLMOPT_MAXCONNECTS` 0, a multi handle bounds its idle connections exactly as libcurl 8.23.0 does.

## Context

Found by BL-6543 (2026-12-07). The engine sizes `CURLMOPT_MAXCONNECTS` 0 as 4 times the added transfers (`CloseIdleConnectionsBeyondMaxConnects`, and `MultiOptions` documents it so). libcurl 8.23.0 (tag `curl-8_23_0`) instead uses `attached * 2` with a one-second minimum idle age before an idle connection may be closed for the limit (`lib/conncache.c:725-728`, in `cpool_conn_now_idle` at lines 706-750); a set `multi->maxconnects` is used as is (`lib/multi.c:3365-3369`). Check the 4x figure's origin (an older curl, or a misreading) before changing it.

## Acceptance criteria

- [x] With `CURLMOPT_MAXCONNECTS` 0, the limit is twice the attached transfers and an idle connection younger than one second is not closed for the limit, as 8.23.0's `cpool_conn_now_idle`; Notes cite the source lines.
- [x] `MultiOptions`' and `Libcurl`'s doc comments for the option say the same.
- [x] A focused unit test in `Transfer/Engine/Curl.Engine.UnitTests` (`MultiIdleConnectionLimitTests.cs`) pins both the limit and the minimum age with an injected `TimeProvider`.
- [x] Every new test is platform-neutral (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean, `dotnet test --filter "TestCategory!=Integration"` is green for the changed projects, and `Measure-CodeQuality.ps1 -Library <name>` lists no failing member for each changed library.

## Notes

**Cause.** The 4x was the engine's own figure from BL-2468 / ADR-0605 (`DefaultConnectsPerTransfer = 4`), a rule of older libcurl (the multi handle's cache was 4 times the easy handles), never re-measured against 8.23.0. It also had no minimum idle age, so a connection that had only just gone idle could be closed for the guessed size.

**libcurl 8.23.0 (tag curl-8_23_0, `lib/conncache.c`, `cpool_conn_now_idle`, lines 706-750).** `if(!data->multi->maxconnects)` the limit is `attached * 2` (`Curl_multi_xfers_attached`, `lib/multi.c:4192`, the transfers added to the multi handle, the admin handle discounted; saturating at `UINT32_MAX`) and `min_age_ms = 1000` ("We are guessing. So, only evict a seemingly superfluous connection when has not been used for this long"); else the limit is `multi->maxconnects` with `min_age_ms` 0. When the pool holds more connections than the limit (`num_conns > maxconnects`, idle and in use together), `cpool_get_oldest_idle` (`conncache.c:368-395`) picks the oldest idle connection whose idle time is `>= min_age_ms`; none qualifying means nothing is closed.

**Fix.** `ConnectionCache.CloseIdleBeyondAsync(keep, minimumIdleAge)` (the one-argument form passes zero) closes the oldest idle connections beyond `keep`, stopping at the first one idle for less than the age, on the cache's injected `TimeProvider`. `ManagedMultiTransfer` uses `DefaultConnectsPerTransfer = 2` and `MinimumIdleAgeBeforeClosingForGuessedSize` = 1 s when `MaxConnects` is 0 or less (through a new `CloseIdleConnectionsBeyondOnceIdleFor` step that `ManagedCurlEngine.CreateMulti` sets), and the previous path with no age when `MaxConnects` is set. Doc comments corrected in `MultiOptions`, `CurlMultiOption` (Libcurl), ADR-0605 item 5 and the engine's `CLAUDE.md`. Tests: `MultiIdleConnectionLimitTests` (Engine; limit 2 per transfer, ages 0/999/1000 ms, old and young mixed, a set `MaxConnects` closes at any age) and one `ConnectionCacheTests` case. The old `PerformAsync_MaxConnectsZero_KeepsFourIdleConnectionsForEachTransferInTheHandle` test, which pinned 4 and ran on the real clock, is replaced by these. BL-6543's `MaxConnectionsPerHostReuseTests` stays green.

**Touched beyond `touches`.** `ConnectionCache.cs` in Curl.Networking.UnitLibrary, its test, and the doc comments above.

**Not verified.** libcurl closes at most one connection per hand-back where the engine closes down to the limit at once (as ADR-0605 already noted); not measured against a real libcurl binary, only against the 8.23.0 source.
## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 18ff7ef4 a2d1e160 b078a860 b3e3210a 77c66be0.
- 2026-12-07: Doing -> Done. Idle cache sized as libcurl 8.23.0 (2 per attached transfer, 1 s minimum idle age); tests and quality clean
