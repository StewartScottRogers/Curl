---
id: BL-6477
title: Re-close GF-0103: A URL with a blank in its host ('local host') is rejected as 'Malformed input to a URL function' where curl 8.23.0 says 'Bad hostname'
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Protocol.Abstractions.UnitLibrary, Curl.Protocol.Abstractions.UnitTests]
requirement: none
created: 2026-12-06
completed: 2026-12-11
---
# BL-6477 — Re-close GF-0103: A URL with a blank in its host ('local host') is rejected as 'Malformed input to a URL function' where curl 8.23.0 says 'Bad hostname'

## Goal

Curl behaves as curl 8.23.0 does for every item of gap finding GF-0103 (A URL with a blank in its host ('local host') is rejected as 'Malformed input to a URL function' where curl 8.23.0 says 'Bad hostname'), so a later gap analysis measures each of `behaviour:test423` as `match`.

## Context

This is a Re-close task: every earlier task for GF-0103 ([BL-6256]) is Done, but the latest gap analysis still measures a gap, so the fix did not hold.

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

- [x] `behaviour:test423`: Curl answers what curl 8.23.0 answers, `reference curl exits 0; stdout 134 bytes: 127.0.0.1+/423+http+uuuu+pppp+18990+qqqq+ffff\x0Ahello2000+/423+h55p+++1+qqqq+ffff\x0A+++++++\x0A127.0.0.1+/423+http+u22u+p22p+18990+qqqq+ffff\x0A`, so the item measures `match`.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

Re-measured 2026-12-11 on origin/work/dark-factory 1e7806f605 (no code change): ran dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- "$env:LOCALAPPDATA/Curl/gap/upstream/8.23.0/tests/data" C:/Temp/gapt/raw.json (all 2138 cases), then Gap/Tools/ConvertTo-BehaviourMeasurement.ps1 -ReferenceFeatures <the Features and Protocols names of C:\Windows\System32\curl.exe 8.23.0 Schannel>. All 1 named cases measure match (1 passed, 0 excluded). Whole run: 1898 passed, 1 failed (case 165, not named here), 239 skipped; the earlier gap came from a run against curl 8.22.0 data and a Debug-build reference. No --ai-help change; no option touched.

## Log

- 2026-12-06: Created.
- 2026-12-06: Backlog -> Deferred. Not needed: filed by gap run 2026-12-06_1618, whose Windows reference fell back to Git's curl 8.22.0; the rerun 2026-12-06_1744 against curl 8.23.0 measured every item as match and closed the finding
- 2026-12-10: Deferred -> Backlog. Undeferred on Stewart's request (2026-12-10): work the gap findings.
- 2026-12-11: Backlog -> Doing. Criteria at claim: fd0cbfc1 1fd5de8c 28346828.
- 2026-12-11: Doing -> Done. Already fixed: re-measured on Windows against the 8.23.0 tests/data; no code change.
