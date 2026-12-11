---
id: BL-6476
title: Re-close GF-0012: Malformed or unusual response heads give the wrong exit code (HTTP/0.9 under -I, header starting with whitespace, 100 without a final response, NUL in a trailer)
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Protocol.Http.UnitLibrary, Curl.Protocol.Http.UnitTests]
requirement: none
created: 2026-12-06
completed: 2026-12-11
---
# BL-6476 — Re-close GF-0012: Malformed or unusual response heads give the wrong exit code (HTTP/0.9 under -I, header starting with whitespace, 100 without a final response, NUL in a trailer)

## Goal

Curl behaves as curl 8.23.0 does for every item of gap finding GF-0012 (Malformed or unusual response heads give the wrong exit code (HTTP/0.9 under -I, header starting with whitespace, 100 without a final response, NUL in a trailer)), so a later gap analysis measures each of `behaviour:test1144`, `behaviour:test1473`, `behaviour:test1480`, `behaviour:test2106`, `behaviour:test262`, `behaviour:test1416` as `match`.

## Context

This is a Re-close task: every earlier task for GF-0012 ([BL-1805, BL-2005, BL-6252]) is Done, but the latest gap analysis still measures a gap, so the fix did not hold.

- Finding: GF-0012, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: High. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `behaviour:test1144`, `behaviour:test1473`, `behaviour:test1480`, `behaviour:test2106`, `behaviour:test262`, `behaviour:test1416`.
- Targeted curl version: 8.23.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.23.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

Every item expects 'upstream test<N> passes'. test1144 (-I --http0.9, body only): <verify><errorcode> expected exit code 8, got 0. test1473 (first header line starts with a space): expected 0, got 8. test1480 (HTTP/1.1 100 Continue, then body with no final head): expected 8, got 1. test2106 (NUL byte in a chunked trailer): expected 8, got 0. The reference curl agrees with upstream on test1144, test1473, test1480 and test2106. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- "$env:LOCALAPPDATA/Curl/gap/upstream/8.21.0/tests/data" C:/Temp/gap/raw.json 1144,1473,1480,2106

Suggestion, copied from the finding:

In Curl.Protocol.Http.UnitLibrary's HttpResponseHeadReader and HttpChunkedDecoder: (1) a HEAD (-I) answered by an HTTP/0.9 body is a weird server reply, exit 8; (2) fold, rather than reject, a first header line that starts with whitespace, as curl 8.21.0 does; (3) after a 1xx, bytes that do not start a status line are a weird server reply (8), not the HTTP/0.9 refusal (1); (4) a NUL byte in a trailer line fails with exit 8.

## Acceptance criteria

- [x] `behaviour:test1144`: Curl answers what curl 8.23.0 answers, `reference curl exits 8; stdout 0 bytes: `, so the item measures `match`.
- [x] `behaviour:test1473`: Curl answers what curl 8.23.0 answers, `reference curl exits 0; stdout 0 bytes: `, so the item measures `match`.
- [x] `behaviour:test1480`: Curl answers what curl 8.23.0 answers, `reference curl exits 8; stdout 0 bytes: `, so the item measures `match`.
- [x] `behaviour:test2106`: Curl answers what curl 8.23.0 answers, `reference curl exits 8; stdout 0 bytes: `, so the item measures `match`.
- [x] `behaviour:test262`: Curl answers what curl 8.23.0 answers, `reference curl exits 8; stdout 0 bytes: `, so the item measures `match`.
- [x] `behaviour:test1416`: Curl answers what curl 8.23.0 answers, `reference curl exits 56; stdout 0 bytes: `, so the item measures `match`.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

Re-measured 2026-12-11 on origin/work/dark-factory 1e7806f605 (no code change): ran dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- "$env:LOCALAPPDATA/Curl/gap/upstream/8.23.0/tests/data" C:/Temp/gapt/raw.json (all 2138 cases), then Gap/Tools/ConvertTo-BehaviourMeasurement.ps1 -ReferenceFeatures <the Features and Protocols names of C:\Windows\System32\curl.exe 8.23.0 Schannel>. All 6 named cases measure match (6 passed, 0 excluded). Whole run: 1898 passed, 1 failed (case 165, not named here), 239 skipped; the earlier gap came from a run against curl 8.22.0 data and a Debug-build reference. No --ai-help change; no option touched.

## Log

- 2026-12-06: Created.
- 2026-12-06: Backlog -> Deferred. Not needed: filed by gap run 2026-12-06_1618, whose Windows reference fell back to Git's curl 8.22.0; the rerun 2026-12-06_1744 against curl 8.23.0 measured every item as match and closed the finding
- 2026-12-10: Deferred -> Backlog. Undeferred on Stewart's request (2026-12-10): work the gap findings.
- 2026-12-11: Backlog -> Doing. Criteria at claim: 788c5156 0a026a7c 1ce6ee5c 98460b6b e5741d04 50bd92dd 1fd5de8c 28346828.
- 2026-12-11: Doing -> Done. Already fixed: re-measured on Windows against the 8.23.0 tests/data; no code change.
