---
id: BL-6317
title: Re-close GF-0023: -w '\n' written to stdout on Windows ends in CR LF where upstream expects LF
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Output.UnitLibrary, Curl.Output.UnitTests, Curl.Console, Curl.Console.UnitTests]
requirement: none
created: 2026-12-03
completed: 2026-12-11
---
# BL-6317 — Re-close GF-0023: -w '\n' written to stdout on Windows ends in CR LF where upstream expects LF

## Goal

Curl behaves as curl 8.23.0 does for every item of gap finding GF-0023 (-w '\n' written to stdout on Windows ends in CR LF where upstream expects LF), so a later gap analysis measures each of `behaviour:test1341` as `match`.

## Context

This is a Re-close task: every earlier task for GF-0023 ([BL-1816]) is Done, but the latest gap analysis still measures a gap, so the fix did not hold.

- Finding: GF-0023, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: High. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `behaviour:test1341`.
- Targeted curl version: 8.23.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.23.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

behaviour:test1341 (-J -O -D - -w 'curl saved to filename %{filename_effective}\n') expected 'upstream test1341 passes', actual: <verify><file2> stdout1341 differs at byte 342 (line 9): expected '... name1341\n', got '... name1341\r\n'. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- "$env:LOCALAPPDATA/Curl/gap/upstream/8.21.0/tests/data" C:/Temp/gap/raw.json 1341

Suggestion, copied from the finding:

In Curl.Output.UnitLibrary / Curl.Console's -w writer, write a -w line feed to stdout as LF, as upstream's <file2> expects. Keep CR LF only for the %output{} file targets ADR-0081 covers, unless a fresh measurement of the Windows reference curl shows CR LF on stdout too. In that case record it in the item's notes for a 'reference-diverges' cross-check.

## Acceptance criteria

- [x] `behaviour:test1341`: Curl answers what curl 8.23.0 answers, `reference curl exits 0; stdout 277 bytes: HTTP/1.1 200 OK\x0D\x0ADate: Tue, 09 Nov 2010 14:49:00 GMT\x0D\x0AServer: test-server/fake\x0D\x0AContent-Length: 6\x0D\x0AConnection: close\x0D\x0AContent-Type: text/html\x0D\x0AContent-Disposition: filename=name1341; charset=funny; op`, so the item measures `match`.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

Re-measured 2026-12-11 on origin/work/dark-factory 1e7806f605 (no code change): ran dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- "$env:LOCALAPPDATA/Curl/gap/upstream/8.23.0/tests/data" C:/Temp/gapt/raw.json (all 2138 cases), then Gap/Tools/ConvertTo-BehaviourMeasurement.ps1 -ReferenceFeatures <the Features and Protocols names of C:\Windows\System32\curl.exe 8.23.0 Schannel>. All 1 named cases measure match (1 passed, 0 excluded). Whole run: 1898 passed, 1 failed (case 165, not named here), 239 skipped; the earlier gap came from a run against curl 8.22.0 data and a Debug-build reference. No --ai-help change; no option touched.

## Log

- 2026-12-03: Created.
- 2026-12-03: Backlog -> Deferred. Not needed: gap run 2026-12-03_1618 re-measured every item of this finding as match on Windows against the curl 8.23.0 Schannel reference, and closed the finding. The gap came from run 2026-12-03_1440, whose Windows reference was Git for Windows' curl 8.22.0 (documents fallback).
- 2026-12-10: Deferred -> Backlog. Undeferred on Stewart's request (2026-12-10): work the gap findings.
- 2026-12-11: Backlog -> Doing. Criteria at claim: 31ab8d9c 1fd5de8c 28346828.
- 2026-12-11: Doing -> Done. Already fixed: re-measured on Windows against the 8.23.0 tests/data; no code change.
