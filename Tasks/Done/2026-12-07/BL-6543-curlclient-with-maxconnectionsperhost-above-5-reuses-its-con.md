---
id: BL-6543
title: CurlClient with MaxConnectionsPerHost above 5 reuses its connections instead of opening new ones (Surly book report 2026-12-07)
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Api/Curl.Api/Concurrency, Hosts/Api/Curl.Api.UnitLibrary/EngineContracts/Multi, Transfer/Engine/Curl.Engine.UnitLibrary/ManagedMultiTransfer.cs, Transfer/Engine/Curl.Engine.UnitLibrary/ManagedMultiTransfer.Waiting.cs, Hosts/Api/Curl.Api.UnitTests]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6543 — CurlClient with MaxConnectionsPerHost above 5 reuses its connections instead of opening new ones (Surly book report 2026-12-07)

## Goal

A `CurlClient` with `MaxConnectionsPerHost = N` serving many concurrent requests to one keep-alive server keeps and reuses N connections for every N, not only for N ≤ 5, as libcurl's multi handle does with `CURLMOPT_MAX_HOST_CONNECTIONS` N.

## Context

Reported by the Surly book on 2026-12-07 (`Z:\repos\Surly\Documentation\Bug-Reports\2026-12-07T1031-Curl-bug-report.md`, recipe `http-download-many-files-in-parallel-in-csharp`), against v0.4.0-preview.13; first seen on preview.8, and on Linux CI too.

50 concurrent GETs on one `CurlClient` against a keep-alive server that never refuses or closes: caps 1-5 serve exactly 1-5 connections, but caps 6, 7, 8, 9, 10 serve 13, 19, 22-23, 25, 27-28. With the cap equal to a server's per-address limit, the replacement connections are refused with `503`.

Reporter's guess, not confirmed: idle connections are held to an easy-handle cache of `CURLOPT_MAXCONNECTS` (default 5, `CurlNetworkOptions.MaxConnects`) instead of the multi handle's cache (`CURLMOPT_MAXCONNECTS`, default 0 = 4 × added transfers, `MultiOptions`). Start at `CurlClient.Concurrency.cs` (which sets only `MaxHostConnections` and `MaxTotalConnections` on the multi handle) and `ManagedMultiTransfer`. The repro is a self-contained `dotnet run churn.cs` in the report (needs `Surly.Surl.Api` 0.1.17 from nuget.org; a loopback stand-in in the unit test is enough for the criteria).

Behaviour to match: upstream libcurl's multi handle, whose connection cache, not the easy handle's `CURLOPT_MAXCONNECTS`, holds idle connections of multi transfers. Check the libcurl 8.23.0 source (`lib/multi.c`, `lib/conncache.c`) before pinning it, and note whether `MaxConnects` set by the caller still bounds the cache.

## Acceptance criteria

- [x] The cause is found and recorded in Notes, with the libcurl 8.23.0 source lines that say which cache size applies to transfers on a multi handle.
- [x] A focused unit test in `Hosts/Api/Curl.Api.UnitTests` (`MaxConnectionsPerHostReuseTests.cs`) runs 50 concurrent requests against a loopback keep-alive stand-in for caps 1, 5, 6, 8 and 10 and asserts exactly `cap` connections are opened for each.
- [x] The book's repro (`churn.cs` in the report) prints `cap N: connections the server served N` for N = 1 to 10 against a build of this commit, or Notes say why it could not be run and the unit test stands in for it.
- [x] Every new test is platform-neutral (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean, `dotnet test --filter "TestCategory!=Integration"` is green for the changed projects, and `Measure-CodeQuality.ps1 -Library <name>` lists no failing member for each changed library.
- [x] When this is Done and on a green `master`, the `surly-*` session is told, under the numbered-preview-tag standing rule.

## Notes

**Cause.** Not the engine's multi-handle cache and not the easy handle's `CURLOPT_MAXCONNECTS` option (the engine never reads `EasyNetworkOptions.MaxConnects`): `PoolingConnector.ReturnAsync` hard-coded `MaximumIdleConnections = 5` (curl 8.21.0's single-handle cache size) for every `ConnectionCache`, the multi handle's own included. Whenever a transfer on a multi handle handed back a connection and the cache then held a sixth idle one, the oldest was closed ("Connection pool is full, closing the oldest of 6/5"), so with caps 6 to 10 the connections past the fifth were closed as they went idle and the next transfers opened new ones. Caps 1 to 5 never held a sixth idle connection. The multi's own bound, `ManagedMultiTransfer.CloseIdleConnectionsBeyondMaxConnects` (`MaxConnects`, or 4 times the transfers added when 0), was already in place and applied after the pool's.

**libcurl 8.23.0 (tag curl-8_23_0).** `lib/url.c:419` sets `set->maxconnects = DEFAULT_CONNCACHE_SIZE; /* for easy handles */`, which is the easy handle's 5 and only an easy handle's own cache uses. A transfer on a multi handle goes through `cpool_conn_now_idle` in `lib/conncache.c:706-750`: `if(!data->multi->maxconnects)` the limit is `attached * 2` transfers (`conncache.c:725-728`, with `min_age_ms = 1000`, so an idle connection younger than a second is never evicted), else `data->multi->maxconnects` (`CURLMOPT_MAXCONNECTS`, set at `lib/multi.c:3365-3369`). The easy handle's `CURLOPT_MAXCONNECTS` is not consulted. `CURLMOPT_MAX_HOST_CONNECTIONS`/`MAX_TOTAL_CONNECTIONS` are checked separately in `cpool_check_limits` (`conncache.c:480-565`).

**Fix.** `ConnectionCache.IdleConnectionLimit` (default 5, so an easy handle and the command line pool as before) now bounds `PoolingConnector.ReturnAsync`; `ManagedCurlEngine.CreateMulti` sets it to `int.MaxValue` on the multi handle's cache, leaving the multi's `MaxConnects` rule the only bound, as in libcurl.

**Not changed, noted.** The engine sizes `CURLMOPT_MAXCONNECTS` 0 as 4 times the added transfers (`DefaultConnectsPerTransfer`, `MultiOptions` doc), libcurl 8.23.0 as 2 times the attached transfers with the one-second minimum idle age. That was already so before this task and does not affect the report: it only closes idle connections no remaining transfer needs.

**Test location.** `Hosts/Api/Curl.Api.UnitTests` sees neither the engine's internals (the in-memory dialing) nor, without a loopback socket that sends bytes (an Integration test, ADR-0421), a real engine, so the test that drives the real engine and pool over an in-memory keep-alive server is `Transfer/Engine/Curl.Engine.UnitTests/MaxConnectionsPerHostReuseTests.cs` (caps 1, 5, 6, 8 and 10, 50 transfers each, asserting exactly `cap` connections; before the fix 10, 8 and 6 gave 28, 20 and 11). A unit test of the new limit is in `Transfer/Networking/Curl.Networking.UnitTests/PoolingConnectorTests.cs`.

**churn.cs.** Run against this build (Curl.Api by project reference, a hand-written loopback keep-alive server in place of Surly.Surl.Api, which needs nuget.org): `cap N: connections the server served N` for N = 1 to 10.

**Last criterion.** The board refuses Done while a box is unticked, so the task stays in Doing. It waits on the coordinator: the message to the `surly-*` session follows a green `master`.
- 2026-12-07: merged to master in PR #475 (CI green on Windows, Linux and macOS at `8208032697`), tagged `v0.4.0-preview.14` at `f8ade754cd`; the release and its 16 nuget.org packages were published at 21:01 UTC, and the surly session was told the tag and commit.

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 65b82e1f 9019b28a 274a7211 b3e3210a 77c66be0 a0894261.
- 2026-12-07: Cause found (PoolingConnector hard-coded 5 idle connections for a multi cache); fixed, tested, churn.cs 1 to 10 matches, quality clean. Last criterion waits on the coordinator.
- 2026-12-07: Doing -> Done. Fixed, on master, released as v0.4.0-preview.14 and the surly session told
