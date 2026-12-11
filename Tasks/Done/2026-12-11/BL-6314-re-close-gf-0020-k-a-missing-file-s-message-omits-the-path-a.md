---
id: BL-6314
title: Re-close GF-0020: -K: a missing file's message omits the path, and a Unicode quote in a config file is read differently
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Cli.UnitLibrary, Curl.Cli.UnitTests]
requirement: none
created: 2026-12-03
completed: 2026-12-11
---
# BL-6314 — Re-close GF-0020: -K: a missing file's message omits the path, and a Unicode quote in a config file is read differently

## Goal

Curl behaves as curl 8.23.0 does for every item of gap finding GF-0020 (-K: a missing file's message omits the path, and a Unicode quote in a config file is read differently), so a later gap analysis measures each of `behaviour:test411`, `behaviour:test470` as `match`.

## Context

This is a Re-close task: every earlier task for GF-0020 ([BL-1813, BL-1973, BL-2078]) is Done, but the latest gap analysis still measures a gap, so the fix did not hold.

- Finding: GF-0020, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: High. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `behaviour:test411`, `behaviour:test470`.
- Targeted curl version: 8.23.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.23.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

Both items expect 'upstream test<N> passes'. test411 (-K <LOGDIR>/missing): <verify><stderr> differs at byte 30 (line 1): expected "curl: cannot read config from '<LOGDIR>/missing'", got 'curl: cannot read config from '. test470 (config file with a Unicode quote character): request differs at byte 77 from the reference curl, which exits 0. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- "$env:LOCALAPPDATA/Curl/gap/upstream/8.21.0/tests/data" C:/Temp/gap/raw.json 411,470

Suggestion, copied from the finding:

In Curl.Cli.UnitLibrary's config-file reader: put the quoted path in 'cannot read config from '<path>''. Read a Unicode quote character (U+201C/U+201D) in a config value as curl 8.21.0 does: keep the bytes literally and write its warning, so the request matches the reference.

## Acceptance criteria

- [x] `behaviour:test411`: Curl answers what curl 8.23.0 answers, `upstream test411 passes`, so the item measures `match`.
- [x] `behaviour:test470`: Curl answers what curl 8.23.0 answers, `reference curl exits 0; stdout 0 bytes: `, so the item measures `match`.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

Re-measured 2026-12-11 on origin/work/dark-factory 1e7806f605 (no code change): ran dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- "$env:LOCALAPPDATA/Curl/gap/upstream/8.23.0/tests/data" C:/Temp/gapt/raw.json (all 2138 cases), then Gap/Tools/ConvertTo-BehaviourMeasurement.ps1 -ReferenceFeatures <the Features and Protocols names of C:\Windows\System32\curl.exe 8.23.0 Schannel>. All 2 named cases measure match (2 passed, 0 excluded). Whole run: 1898 passed, 1 failed (case 165, not named here), 239 skipped; the earlier gap came from a run against curl 8.22.0 data and a Debug-build reference. No --ai-help change; no option touched.

## Log

- 2026-12-03: Created.
- 2026-12-03: Backlog -> Deferred. Not needed: gap run 2026-12-03_1618 re-measured every item of this finding as match on Windows against the curl 8.23.0 Schannel reference, and closed the finding. The gap came from run 2026-12-03_1440, whose Windows reference was Git for Windows' curl 8.22.0 (documents fallback).
- 2026-12-10: Deferred -> Backlog. Undeferred on Stewart's request (2026-12-10): work the gap findings.
- 2026-12-11: Backlog -> Doing. Criteria at claim: bbeaa42c bde6d82c 1fd5de8c 28346828.
- 2026-12-11: Doing -> Done. Already fixed: re-measured on Windows against the 8.23.0 tests/data; no code change.
