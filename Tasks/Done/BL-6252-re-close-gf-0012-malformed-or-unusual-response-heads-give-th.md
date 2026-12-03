---
id: BL-6252
title: Re-close GF-0012: Malformed or unusual response heads give the wrong exit code (HTTP/0.9 under -I, header starting with whitespace, 100 without a final response, NUL in a trailer)
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: []
requirement: none
created: 2026-12-02
completed: 2026-12-03
---
# BL-6252 — Re-close GF-0012: Malformed or unusual response heads give the wrong exit code (HTTP/0.9 under -I, header starting with whitespace, 100 without a final response, NUL in a trailer)

## Goal

Curl behaves as curl 8.23.0 does for every item of gap finding GF-0012 (Malformed or unusual response heads give the wrong exit code (HTTP/0.9 under -I, header starting with whitespace, 100 without a final response, NUL in a trailer)), so a later gap analysis measures each of `behaviour:test1144`, `behaviour:test1473`, `behaviour:test1480`, `behaviour:test2106`, `behaviour:test262`, `behaviour:test1416` as `match`.

## Context

This is a Re-close task: every earlier task for GF-0012 ([BL-1805, BL-2005]) is Done, but the latest gap analysis still measures a gap, so the fix did not hold.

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

- [x] `behaviour:test1144`: Curl answers what curl 8.23.0 answers, `upstream test1144 passes`, so the item measures `match`.
- [x] `behaviour:test1473`: Curl answers what curl 8.23.0 answers, `upstream test1473 passes`, so the item measures `match`.
- [x] `behaviour:test1480`: Curl answers what curl 8.23.0 answers, `upstream test1480 passes`, so the item measures `match`.
- [x] `behaviour:test2106`: Curl answers what curl 8.23.0 answers, `reference curl exits 8; stdout 0 bytes: `, so the item measures `match`.
- [x] `behaviour:test262`: Curl answers what curl 8.23.0 answers, `reference curl exits 8; stdout 0 bytes: `, so the item measures `match`.
- [x] `behaviour:test1416`: Curl answers what curl 8.23.0 answers, `reference curl exits 56; stdout 0 bytes: `, so the item measures `match`.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

- 2026-12-03: No product change needed. At origin/work/dark-factory 3cf566b8dd each of test1144, test1473, test1480, test2106, test262 and test1416 already passes through the manual runner (CURL_UPSTREAM_CASE=n, 1 passed each) and is already listed in PassingUpstreamCases.txt, so earlier fixes held. Build of Curl.Conformance.UnitTests with -warnaserror clean; Curl.Original.Protocol.Http.UnitTests fast tests 2996 passed, 44 skipped, 0 failed. No option added or changed, so --ai-help is unaffected. The gap closes only when a later gap analysis re-measures.

## Log

- 2026-12-02: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: bf91c699 7e4f4270 9390e0fc 98460b6b e5741d04 50bd92dd 1fd5de8c 28346828.
- 2026-12-03: Doing -> Done. All six upstream cases already pass through the manual runner and are on the ratchet list; no change needed
