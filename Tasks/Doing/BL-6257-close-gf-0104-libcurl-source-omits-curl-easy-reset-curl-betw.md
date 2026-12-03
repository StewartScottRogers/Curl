---
id: BL-6257
title: Close GF-0104: --libcurl source omits curl_easy_reset(curl) between --next transfers
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Cli.UnitLibrary, Curl.Cli.UnitTests]
requirement: none
created: 2026-12-02
completed:
---
# BL-6257 — Close GF-0104: --libcurl source omits curl_easy_reset(curl) between --next transfers

## Goal

Curl behaves as curl 8.23.0 does for every item of gap finding GF-0104 (--libcurl source omits curl_easy_reset(curl) between --next transfers), so a later gap analysis measures each of `behaviour:test1679`, `behaviour:test1687` as `match`.

## Context

- Finding: GF-0104, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: High. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `behaviour:test1679`, `behaviour:test1687`.
- Targeted curl version: 8.23.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.23.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

test1687: <verify><file> (test1687.c) differs at byte 1753 (line 46): expected "  curl_easy_reset(curl);\r\n", got "  curl_easy_setopt(curl, CURLOPT_VERBOSE, 1L);\r\n". test1679 differs at byte 1781 (line 44) in the same way. Upstream test1687 is named '--libcurl resets the handle between --next operations'. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- <release>/tests/data $env:TEMP/raw.json 1687

Suggestion, copied from the finding:

In Curl.Cli.UnitLibrary/LibcurlSourceCode.cs, make BodyLines write '  curl_easy_reset(curl);' before each transfer's option lines, from the second transfer on (after the previous transfer's 'result = curl_easy_perform(curl);' and its blank line), as curl 8.23.0 does.

## Acceptance criteria

- [ ] `behaviour:test1679`: Curl answers what curl 8.23.0 answers, `upstream test1679 passes`, so the item measures `match`.
- [ ] `behaviour:test1687`: Curl answers what curl 8.23.0 answers, `upstream test1687 passes`, so the item measures `match`.
- [ ] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [ ] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: 3d28bf2c a14b3236 1fd5de8c 28346828.
