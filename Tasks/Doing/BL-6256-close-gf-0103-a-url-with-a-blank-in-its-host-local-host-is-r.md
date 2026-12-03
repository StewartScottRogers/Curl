---
id: BL-6256
title: Close GF-0103: A URL with a blank in its host ('local host') is rejected as 'Malformed input to a URL function' where curl 8.23.0 says 'Bad hostname'
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Protocol.Abstractions.UnitLibrary, Curl.Protocol.Abstractions.UnitTests]
requirement: none
created: 2026-12-02
completed:
---
# BL-6256 — Close GF-0103: A URL with a blank in its host ('local host') is rejected as 'Malformed input to a URL function' where curl 8.23.0 says 'Bad hostname'

## Goal

Curl behaves as curl 8.23.0 does for every item of gap finding GF-0103 (A URL with a blank in its host ('local host') is rejected as 'Malformed input to a URL function' where curl 8.23.0 says 'Bad hostname'), so a later gap analysis measures each of `behaviour:test423` as `match`.

## Context

- Finding: GF-0103, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: Medium. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `behaviour:test423`.
- Targeted curl version: 8.23.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.23.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

Cross-check (was match; in-process and out-of-process differ), actual 'stderr differs'. Expected 'reference curl exits 0; stdout 134 bytes'; stdout and the exit code match. For the URL argument "local host", the reference writes 'curl: (3) URL rejected: Bad hostname' and Curl writes 'curl: (3) URL rejected: Malformed input to a URL function'. Reproduce: Record-CurlExchange.ps1 with test423's command line (tests/data/test423).

Suggestion, copied from the finding:

In Curl.Protocol.Abstractions.UnitLibrary/CurlUrlParser.cs, stop IsMalformedInput from rejecting a blank that sits inside the authority's host. Let the host check reject it as CurlUrlRejection.BadHostname, as curl 8.23.0's urlapi does. Keep MalformedInput for a blank in the scheme, user info, path, query or fragment. Check that Curl.Engine.UnitLibrary/ManagedCurlUrlHandle (HoldsDisallowedSpace) still agrees with libtest 1560's tables.

## Acceptance criteria

- [ ] `behaviour:test423`: Curl answers what curl 8.23.0 answers, `reference curl exits 0; stdout 134 bytes: 127.0.0.1+/423+http+uuuu+pppp+18990+qqqq+ffff\x0Ahello2000+/423+h55p+++1+qqqq+ffff\x0A+++++++\x0A127.0.0.1+/423+http+u22u+p22p+18990+qqqq+ffff\x0A`, so the item measures `match`.
- [ ] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [ ] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: fd0cbfc1 1fd5de8c 28346828.
