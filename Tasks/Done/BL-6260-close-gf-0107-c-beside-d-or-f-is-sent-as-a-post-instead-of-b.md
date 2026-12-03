---
id: BL-6260
title: Close GF-0107: -C - beside -d or -F is sent as a POST instead of being refused with exit 43 'HTTP upload cannot be resumed'
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Cli.UnitLibrary, Curl.Cli.UnitTests]
requirement: none
created: 2026-12-02
completed: 2026-12-03
---
# BL-6260 — Close GF-0107: -C - beside -d or -F is sent as a POST instead of being refused with exit 43 'HTTP upload cannot be resumed'

## Goal

Curl behaves as curl 8.23.0 does for every item of gap finding GF-0107 (-C - beside -d or -F is sent as a POST instead of being refused with exit 43 'HTTP upload cannot be resumed'), so a later gap analysis measures each of `behaviour:test2271`, `behaviour:test2272` as `match`.

## Context

- Finding: GF-0107, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: Critical. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `behaviour:test2271`, `behaviour:test2272`.
- Targeted curl version: 8.23.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.23.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

test2271 (-d foobar -C -): <verify><stderr> differs at byte 0 (line 1): expected "curl: (43) HTTP upload cannot be resumed", got the progress meter, then "curl: (52) Empty reply from server". test2272 (-F name=value -C -) is the same. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- <release>/tests/data $env:TEMP/raw.json 2271

Suggestion, copied from the finding:

In Curl.Cli.UnitLibrary/CommandLineParser.cs, make BodyRefusal call ContinueAtWithBodyRefusal when group.ResumeFromOutputSize (-C -) is set as well as when ResumeFrom > 0. A -F form or a -d body sent as a POST then gets CommandLineRefusal.ContinueAtWithBody (exit 43, refused at transfer setup with no progress meter); -G still passes. Explained by ADR-1531: it pinned -C N beside -d/-F but listed -C - as accepted, which upstream 8.23.0's cases 2271 and 2272 contradict.

## Acceptance criteria

- [x] `behaviour:test2271`: Curl answers what curl 8.23.0 answers, `upstream test2271 passes`, so the item measures `match`.
- [x] `behaviour:test2272`: Curl answers what curl 8.23.0 answers, `upstream test2272 passes`, so the item measures `match`.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

Curl.Cli.UnitLibrary CommandLineParser.BodyRefusal now also refuses when -C - (ResumeFromOutputSize) is set, so -d or -F as a POST gives exit 43 at transfer setup; -G still passes. Upstream cases 2271 and 2272 run through the manual runner: both pass, added to PassingUpstreamCases.txt. Cli unit tests updated (-C - with -d or -F now refused, -C - -G -d accepted). Curl.Console.UnitTests retry test used -C - with -d x (now unreachable, refused earlier); its row became -X POST. dotnet build clean, 0 warnings; fast tests pass for Cli (4612), Console (3593), Conformance (4423), Api, Libcurl, Mcp and every other project. Measure-CodeQuality -Library Curl.Cli.UnitLibrary: 0 failing members. No option text changed, so --ai-help is unchanged.

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: e5d7b121 4d6c7216 1fd5de8c 28346828.
- 2026-12-03: Doing -> Done. Fixed: -C - beside -d or -F is refused with exit 43; cases 2271 and 2272 pass.
