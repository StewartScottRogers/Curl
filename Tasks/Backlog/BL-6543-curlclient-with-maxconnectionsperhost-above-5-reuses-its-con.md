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
completed:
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

- [ ] The cause is found and recorded in Notes, with the libcurl 8.23.0 source lines that say which cache size applies to transfers on a multi handle.
- [ ] A focused unit test in `Hosts/Api/Curl.Api.UnitTests` (`MaxConnectionsPerHostReuseTests.cs`) runs 50 concurrent requests against a loopback keep-alive stand-in for caps 1, 5, 6, 8 and 10 and asserts exactly `cap` connections are opened for each.
- [ ] The book's repro (`churn.cs` in the report) prints `cap N: connections the server served N` for N = 1 to 10 against a build of this commit, or Notes say why it could not be run and the unit test stands in for it.
- [ ] Every new test is platform-neutral (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean, `dotnet test --filter "TestCategory!=Integration"` is green for the changed projects, and `Measure-CodeQuality.ps1 -Library <name>` lists no failing member for each changed library.
- [ ] When this is Done and on a green `master`, the `surly-*` session is told, under the numbered-preview-tag standing rule.

## Notes
## Log

- 2026-12-07: Created.
