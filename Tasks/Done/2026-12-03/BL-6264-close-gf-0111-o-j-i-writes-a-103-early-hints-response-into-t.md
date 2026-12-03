---
id: BL-6264
title: Close GF-0111: -O -J -i writes a 103 Early Hints response into the URL-named file, overwriting an existing file, instead of exiting 23
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Console, Curl.Console.UnitTests]
requirement: none
created: 2026-12-02
completed: 2026-12-02
---
# BL-6264 — Close GF-0111: -O -J -i writes a 103 Early Hints response into the URL-named file, overwriting an existing file, instead of exiting 23

## Goal

Curl behaves as curl 8.23.0 does for every item of gap finding GF-0111 (-O -J -i writes a 103 Early Hints response into the URL-named file, overwriting an existing file, instead of exiting 23), so a later gap analysis measures each of `behaviour:test3037` as `match`.

## Context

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

Fix: RemoteHeaderNameStream holds a 1xx head with the final head instead of flushing it at its empty line, so the 103 opens nothing and the 200's Content-Disposition names the file (exit 23, existing file kept). Test3037 passes through the manual runner and is added to PassingUpstreamCases.txt. Measured: dotnet build 0 warnings/errors; Curl.Console.UnitTests 3593 passed, Curl.Conformance.UnitTests 4415 passed; Measure-CodeQuality -Library Curl.Console 0 failing members (100/100, worst CRAP 10). No option added or changed, so --ai-help is unchanged.

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: afec1395 1fd5de8c 28346828.
- 2026-12-02: Doing -> Done. Closed: test3037 passes, quality gate clean
