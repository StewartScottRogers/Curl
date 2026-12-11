---
id: BL-6331
title: Re-close GF-0111: -O -J -i writes a 103 Early Hints response into the URL-named file, overwriting an existing file, instead of exiting 23
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Console, Curl.Console.UnitTests]
requirement: none
created: 2026-12-03
completed: 2026-12-11
---
# BL-6331 — Re-close GF-0111: -O -J -i writes a 103 Early Hints response into the URL-named file, overwriting an existing file, instead of exiting 23

## Goal

Curl behaves as curl 8.23.0 does for every item of gap finding GF-0111 (-O -J -i writes a 103 Early Hints response into the URL-named file, overwriting an existing file, instead of exiting 23), so a later gap analysis measures each of `behaviour:test3037` as `match`.

## Context

This is a Re-close task: every earlier task for GF-0111 ([BL-6264]) is Done, but the latest gap analysis still measures a gap, so the fix did not hold.

- Finding: GF-0111, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: High. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `behaviour:test3037`.
- Targeted curl version: 8.23.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.23.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

test3037 (-O -J -i --output-dir, reply '103 Early Hints' then a 200 with Content-Disposition filename=victim3037, and victim3037 already exists holding 'original'): <verify><file> victim3037 differs at byte 0 (line 1): expected "original", got "HTTP/1.1 103 Early Hints". Upstream expects exit 23. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- <release>/tests/data $env:TEMP/raw.json 3037

Suggestion, copied from the finding:

In Curl.Console/RemoteHeaderNameStream.cs, do not open the output file for a 1xx informational response's header lines. Hold them, or open nothing, until the final response's headers decide the name. A name already taken then fails as it does for a 2xx ('File exists', exit 23) and the existing file is kept, as curl 8.23.0 does.

## Acceptance criteria

- [x] `behaviour:test3037`: Curl answers what curl 8.23.0 answers, `reference curl exits 23; stdout 0 bytes: `, so the item measures `match`.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

Re-measured 2026-12-11 on origin/work/dark-factory 1e7806f605 (no code change): ran dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- "$env:LOCALAPPDATA/Curl/gap/upstream/8.23.0/tests/data" C:/Temp/gapt/raw.json (all 2138 cases), then Gap/Tools/ConvertTo-BehaviourMeasurement.ps1 -ReferenceFeatures <the Features and Protocols names of C:\Windows\System32\curl.exe 8.23.0 Schannel>. All 1 named cases measure match (1 passed, 0 excluded). Whole run: 1898 passed, 1 failed (case 165, not named here), 239 skipped; the earlier gap came from a run against curl 8.22.0 data and a Debug-build reference. No --ai-help change; no option touched.

## Log

- 2026-12-03: Created.
- 2026-12-03: Backlog -> Deferred. Not needed: gap run 2026-12-03_1618 re-measured every item of this finding as match on Windows against the curl 8.23.0 Schannel reference, and closed the finding. The gap came from run 2026-12-03_1440, whose Windows reference was Git for Windows' curl 8.22.0 (documents fallback).
- 2026-12-10: Deferred -> Backlog. Undeferred on Stewart's request (2026-12-10): work the gap findings.
- 2026-12-11: Backlog -> Doing. Criteria at claim: afec1395 1fd5de8c 28346828.
- 2026-12-11: Doing -> Done. Already fixed: re-measured on Windows against the 8.23.0 tests/data; no code change.
