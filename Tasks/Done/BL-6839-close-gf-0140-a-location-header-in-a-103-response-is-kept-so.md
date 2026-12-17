---
id: BL-6839
title: Close GF-0140: A Location header in a 103 response is kept, so a following redirect fails with exit 8 Multiple Location headers
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Original.Protocol.Http.UnitLibrary, Curl.Original.Protocol.Http.UnitTests]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6839 — Close GF-0140: A Location header in a 103 response is kept, so a following redirect fails with exit 8 Multiple Location headers

## Goal

Curl behaves as curl 8.24.0 does for every item of gap finding GF-0140 (A Location header in a 103 response is kept, so a following redirect fails with exit 8 Multiple Location headers), so a later gap analysis measures each of `behaviour:test1816` as `match`.

## Context

- Finding: GF-0140, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: Critical. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `behaviour:test1816`.
- Targeted curl version: 8.24.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.24.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

test1816, a plain GET answered 103 with 'Location: tricky-thing' and then 301 with 'Location: over-there': expected 'reference curl exits 0; stdout 0 bytes: ', actual '<verify><stderr> differs at byte 0 (line 1): expected "http://127.0.0.1:8990/over-there", got the end'. Out of process the reference exits 0 and prints the redirect URL; Curl exits 8, and without --silent prints 'curl: (8) Multiple Location headers'. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- "$env:LOCALAPPDATA/Curl/gap/upstream/8.24.0/tests/data" "$env:TEMP/raw.json" 1816

Suggestion, copied from the finding:

In Curl.Original.Protocol.Http.UnitLibrary, make HttpResponseHeadBuilder.KeepLocation ignore Location while the current head's status is 1xx, as curl 8.24.0's lib/http.c does ('Location:' is read only when k->httpcode/100 >= 2). The builder keeps the first value across all heads and compares later ones with it; StartHead has the status line, so it can record the status. Keep the refusal for two different values from 2xx up. Check the same rule in WsHeaderLines (Curl.Original.Protocol.Ws.UnitLibrary), which says it checks every head, and file it separately if it differs.

## Acceptance criteria

- [x] `behaviour:test1816`: Curl answers what curl 8.24.0 answers, `reference curl exits 0; stdout 0 bytes: `, so the item measures `match`.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 082550bf 1fd5de8c 28346828.
- 2026-12-16: Doing -> Done. Location in a 1xx head is ignored, test1816 matches
