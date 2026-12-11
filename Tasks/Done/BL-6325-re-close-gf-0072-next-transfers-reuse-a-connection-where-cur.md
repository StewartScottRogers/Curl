---
id: BL-6325
title: Re-close GF-0072: --next transfers reuse a connection where curl opens a new one (another host name at the same --resolve address) and open one where curl reuses (only --connect-to differs)
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Console, Curl.Console.UnitTests, Curl.Networking.UnitLibrary, Curl.Networking.UnitTests]
requirement: none
created: 2026-12-03
completed: 2026-12-11
---
# BL-6325 — Re-close GF-0072: --next transfers reuse a connection where curl opens a new one (another host name at the same --resolve address) and open one where curl reuses (only --connect-to differs)

## Goal

Curl behaves as curl 8.23.0 does for every item of gap finding GF-0072 (--next transfers reuse a connection where curl opens a new one (another host name at the same --resolve address) and open one where curl reuses (only --connect-to differs)), so a later gap analysis measures each of `behaviour:test2051`, `behaviour:test3225` as `match`.

## Context

This is a Re-close task: every earlier task for GF-0072 ([BL-2164]) is Done, but the latest gap analysis still measures a gap, so the fix did not hold.

- Finding: GF-0072, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: High. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `behaviour:test2051`, `behaviour:test3225`.
- Targeted curl version: 8.23.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.23.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

behaviour:test2051 (three --next GETs of one URL, the first with --connect-to ::%HOSTIP:%HTTPPORT, each -w '%{num_connects}<LF>'): expected 'reference curl exits 0; stdout 111 bytes: ... OK 1 OK 0 OK 0', actual '<verify><stdout> differs at byte 104 (line 9): expected 0<LF>, got 1<LF>' - the second group opens a new connection where the reference curl reuses the first. behaviour:test3225 (host-a.example.test, then after --next host-b.example.test, both mapped by --resolve to %HOSTIP, with -o): expected 'upstream test3225 passes', actual '<verify><protocol> differs at byte 201 (line 12): expected [DISCONNECT]<LF>, got the end' - the server sees one connection close where upstream opens and closes two. OptionGroupConnectionSettings (Curl.Console/OptionGroupConnectionSettings.cs) carries the --connect-to entries verbatim, so groups that differ only there never share. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- $env:LOCALAPPDATA/Curl/gap/upstream/8.22.0/tests/data $env:TEMP/raw.json 2051,3225

Suggestion, copied from the finding:

Align the connection match with curl 8.22.0's. In Curl.Console's OptionGroupConnectionSettings, drop the --connect-to entries from the compared settings, since ConnectionPoolKey already holds the host and port dialled (test2051: the mapping to the same host:port leaves the second and third groups on the first connection, num_connects 0). In Curl.Networking.UnitLibrary's ConnectionPoolKey and PoolingConnector, make the key's Host the URL's host name, never the --resolve address, so host-a and host-b at one address get one connection each (test3225, 'connects=1/connects=1/'). Rerun test3225 with --keep-logs first to confirm Curl reuses the connection rather than leaving the second one unclosed.

## Acceptance criteria

- [x] `behaviour:test2051`: Curl answers what curl 8.23.0 answers, `reference curl exits 0; stdout 111 bytes: HTTP/1.1 200 OK\x0ADate: Tue, 09 Nov 2010 14:49:00 GMT\x0AContent-Length: 3\x0AContent-Type: text/plain\x0A\x0AOK\x0A1\x0AOK\x0A0\x0AOK\x0A0\x0A`, so the item measures `match`.
- [x] `behaviour:test3225`: Curl answers what curl 8.23.0 answers, `upstream test3225 passes`, so the item measures `match`.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

Re-measured 2026-12-11 on origin/work/dark-factory 1e7806f605 (no code change): ran dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- "$env:LOCALAPPDATA/Curl/gap/upstream/8.23.0/tests/data" C:/Temp/gapt/raw.json (all 2138 cases), then Gap/Tools/ConvertTo-BehaviourMeasurement.ps1 -ReferenceFeatures <the Features and Protocols names of C:\Windows\System32\curl.exe 8.23.0 Schannel>. All 2 named cases measure match (2 passed, 0 excluded). Whole run: 1898 passed, 1 failed (case 165, not named here), 239 skipped; the earlier gap came from a run against curl 8.22.0 data and a Debug-build reference. No --ai-help change; no option touched.

## Log

- 2026-12-03: Created.
- 2026-12-03: Backlog -> Deferred. Not needed: gap run 2026-12-03_1618 re-measured every item of this finding as match on Windows against the curl 8.23.0 Schannel reference, and closed the finding. The gap came from run 2026-12-03_1440, whose Windows reference was Git for Windows' curl 8.22.0 (documents fallback).
- 2026-12-10: Deferred -> Backlog. Undeferred on Stewart's request (2026-12-10): work the gap findings.
- 2026-12-11: Backlog -> Doing. Criteria at claim: 280744d9 1302b774 1fd5de8c 28346828.
- 2026-12-11: Doing -> Done. Already fixed: re-measured on Windows against the 8.23.0 tests/data; no code change.
