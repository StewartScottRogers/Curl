---
id: BL-6262
title: Close GF-0109: A Set-Cookie attribute with an empty name (=path=/x) loses the HttpOnly and Secure attributes after it
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Cookies.UnitLibrary, Curl.Cookies.UnitTests]
requirement: none
created: 2026-12-02
completed:
---
# BL-6262 — Close GF-0109: A Set-Cookie attribute with an empty name (=path=/x) loses the HttpOnly and Secure attributes after it

## Goal

Curl behaves as curl 8.23.0 does for every item of gap finding GF-0109 (A Set-Cookie attribute with an empty name (=path=/x) loses the HttpOnly and Secure attributes after it), so a later gap analysis measures each of `behaviour:test3611` as `match`.

## Context

- Finding: GF-0109, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: High. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `behaviour:test3611`.
- Targeted curl version: 8.23.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.23.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

test3611 (Set-Cookie: session=content;=path=/insane; HttpOnly; Secure; path=/moo, -c jar): <verify><file> dump3611 differs at byte 135 (line 5): expected "#HttpOnly_my-machine\tFALSE\t/moo\tTRUE\t0\tsession\tcontent", got "my-machine\tFALSE\t/moo\tFALSE\t0\tsession\tcontent". Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- <release>/tests/data $env:TEMP/raw.json 3611

Suggestion, copied from the finding:

In Curl.Cookies.UnitLibrary/SetCookieParser.cs, make TryApplyAttribute ignore an attribute part with an empty name (part.Name.Length == 0) and go on to the next part, as curl 8.23.0 does. Today the parts after it are lost. Add a unit test that HttpOnly, Secure and path after '=path=/insane' all apply.

## Acceptance criteria

- [ ] `behaviour:test3611`: Curl answers what curl 8.23.0 answers, `upstream test3611 passes`, so the item measures `match`.
- [ ] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [ ] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: 9a52a8d7 1fd5de8c 28346828.
