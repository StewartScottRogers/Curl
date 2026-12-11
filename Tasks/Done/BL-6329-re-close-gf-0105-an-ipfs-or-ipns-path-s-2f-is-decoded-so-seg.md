---
id: BL-6329
title: Re-close GF-0105: An ipfs:// or ipns:// path's %2F is decoded, so '..' segments climb out of the gateway path
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Core.UnitLibrary, Curl.Core.UnitTests]
requirement: none
created: 2026-12-03
completed: 2026-12-11
---
# BL-6329 — Re-close GF-0105: An ipfs:// or ipns:// path's %2F is decoded, so '..' segments climb out of the gateway path

## Goal

Curl behaves as curl 8.23.0 does for every item of gap finding GF-0105 (An ipfs:// or ipns:// path's %2F is decoded, so '..' segments climb out of the gateway path), so a later gap analysis measures each of `behaviour:test1691`, `behaviour:test1692` as `match`.

## Context

This is a Re-close task: every earlier task for GF-0105 ([BL-6258]) is Done, but the latest gap analysis still measures a gap, so the fix did not hold.

- Finding: GF-0105, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: High. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `behaviour:test1691`, `behaviour:test1692`.
- Targeted curl version: 8.23.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.23.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

test1691: <verify><protocol> differs at byte 5 (line 1): expected "GET /private/gateway/ipfs/bafybeidecnvkrygux6uoukouzps5ofkeevoqland7kopseiod6pzqvjg7u/%2F..%2F..%2F..%2F..%2F..%2Fadmin/config HTTP/1.1", got "GET /admin/config HTTP/1.1". test1692 (ipns) is the same. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- <release>/tests/data $env:TEMP/raw.json 1691

Suggestion, copied from the finding:

In Curl.Core.UnitLibrary/IpfsGatewayRewriter.cs (TryBuildPath, PercentDecode, TryPercentEncodePath), keep an encoded slash in the input path encoded: re-encode a decoded '/' from the ipfs/ipns path as uppercase %2F, as curl 8.23.0 does. The dot segments then stay literal and the request stays under the gateway's /ipfs/<cid>/ prefix. Add unit tests for both schemes.

## Acceptance criteria

- [x] `behaviour:test1691`: Curl answers what curl 8.23.0 answers, `reference curl exits 0; stdout 0 bytes: `, so the item measures `match`.
- [x] `behaviour:test1692`: Curl answers what curl 8.23.0 answers, `reference curl exits 0; stdout 0 bytes: `, so the item measures `match`.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

Re-measured 2026-12-11 on origin/work/dark-factory 1e7806f605 (no code change): ran dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- "$env:LOCALAPPDATA/Curl/gap/upstream/8.23.0/tests/data" C:/Temp/gapt/raw.json (all 2138 cases), then Gap/Tools/ConvertTo-BehaviourMeasurement.ps1 -ReferenceFeatures <the Features and Protocols names of C:\Windows\System32\curl.exe 8.23.0 Schannel>. All 2 named cases measure match (2 passed, 0 excluded). Whole run: 1898 passed, 1 failed (case 165, not named here), 239 skipped; the earlier gap came from a run against curl 8.22.0 data and a Debug-build reference. No --ai-help change; no option touched.

## Log

- 2026-12-03: Created.
- 2026-12-03: Backlog -> Deferred. Not needed: gap run 2026-12-03_1618 re-measured every item of this finding as match on Windows against the curl 8.23.0 Schannel reference, and closed the finding. The gap came from run 2026-12-03_1440, whose Windows reference was Git for Windows' curl 8.22.0 (documents fallback).
- 2026-12-10: Deferred -> Backlog. Undeferred on Stewart's request (2026-12-10): work the gap findings.
- 2026-12-11: Backlog -> Doing. Criteria at claim: aa695877 4e84b3c5 1fd5de8c 28346828.
- 2026-12-11: Doing -> Done. Already fixed: re-measured on Windows against the 8.23.0 tests/data; no code change.
