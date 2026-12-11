---
id: BL-6303
title: Re-close GF-0005: With --anyauth or --proxy-anyauth, a -T upload or -F form that draws a 401/407 is never resent with credentials
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Protocol.Http.UnitLibrary, Curl.Protocol.Http.UnitTests]
requirement: none
created: 2026-12-03
completed: 2026-12-11
---
# BL-6303 — Re-close GF-0005: With --anyauth or --proxy-anyauth, a -T upload or -F form that draws a 401/407 is never resent with credentials

## Goal

Curl behaves as curl 8.23.0 does for every item of gap finding GF-0005 (With --anyauth or --proxy-anyauth, a -T upload or -F form that draws a 401/407 is never resent with credentials), so a later gap analysis measures each of `behaviour:test154`, `behaviour:test155`, `behaviour:test258`, `behaviour:test259`, `behaviour:test1030`, `behaviour:test1071`, `behaviour:test1075` as `match`.

## Context

This is a Re-close task: every earlier task for GF-0005 ([BL-1798, BL-2001, BL-2074]) is Done, but the latest gap analysis still measures a gap, so the fix did not hold.

- Finding: GF-0005, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: High. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `behaviour:test154`, `behaviour:test155`, `behaviour:test258`, `behaviour:test259`, `behaviour:test1030`, `behaviour:test1071`, `behaviour:test1075`.
- Targeted curl version: 8.23.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.23.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

Every item expects 'upstream test<N> passes'. test1030 actual: <verify><protocol> differs at byte 187 (line 11): expected 'PUT /1030 HTTP/1.1', got the end. test1071, test1075, test154 and test155 have the same shape. test259: expected 'Content-Disposition: form-data; name="name"', got the end. test258: expected 'POST http://remotehost:54321/we/want/258 HTTP/1.1', got the end. The reference curl exits 0 on test1075. test1030's 401 keeps the connection alive, so this is not the closed-connection cause. Cause in code: HttpProtocolHandler.RetryAuthorizationAsync answers only when MayRetry holds ('only when its body can be sent again'). The -T file body and the multipart body that were already sent in full are not treated as rewindable, so RetryOfAsync returns no retry. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- "$env:LOCALAPPDATA/Curl/gap/upstream/8.21.0/tests/data" C:/Temp/gap/raw.json 1030,1075,259

Suggestion, copied from the finding:

In Curl.Protocol.Http.UnitLibrary, make HttpProtocolHandler.MayRetry and the upload rewind (TryRewindUpload / HttpRequestBodyWriter) treat a -T file and a -F multipart body as rewindable. Then a 401 under --anyauth, or a 407 under --proxy-anyauth, resends the PUT or POST with the picked scheme's credentials and the whole body, as upstream tests/data/test1030 and test259 expect.

## Acceptance criteria

- [x] `behaviour:test154`: Curl answers what curl 8.23.0 answers, `upstream test154 passes`, so the item measures `match`.
- [x] `behaviour:test155`: Curl answers what curl 8.23.0 answers, `upstream test155 passes`, so the item measures `match`.
- [x] `behaviour:test258`: Curl answers what curl 8.23.0 answers, `upstream test258 passes`, so the item measures `match`.
- [x] `behaviour:test259`: Curl answers what curl 8.23.0 answers, `upstream test259 passes`, so the item measures `match`.
- [x] `behaviour:test1030`: Curl answers what curl 8.23.0 answers, `upstream test1030 passes`, so the item measures `match`.
- [x] `behaviour:test1071`: Curl answers what curl 8.23.0 answers, `upstream test1071 passes`, so the item measures `match`.
- [x] `behaviour:test1075`: Curl answers what curl 8.23.0 answers, `reference curl exits 0; stdout 0 bytes: `, so the item measures `match`.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

Re-measured 2026-12-11 on origin/work/dark-factory 1e7806f605 (no code change): ran dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- "$env:LOCALAPPDATA/Curl/gap/upstream/8.23.0/tests/data" C:/Temp/gapt/raw.json (all 2138 cases), then Gap/Tools/ConvertTo-BehaviourMeasurement.ps1 -ReferenceFeatures <the Features and Protocols names of C:\Windows\System32\curl.exe 8.23.0 Schannel>. All 7 named cases measure match (7 passed, 0 excluded). Whole run: 1898 passed, 1 failed (case 165, not named here), 239 skipped; the earlier gap came from a run against curl 8.22.0 data and a Debug-build reference. No --ai-help change; no option touched.

## Log

- 2026-12-03: Created.
- 2026-12-03: Backlog -> Deferred. Not needed: gap run 2026-12-03_1618 re-measured every item of this finding as match on Windows against the curl 8.23.0 Schannel reference, and closed the finding. The gap came from run 2026-12-03_1440, whose Windows reference was Git for Windows' curl 8.22.0 (documents fallback).
- 2026-12-10: Deferred -> Backlog. Undeferred on Stewart's request (2026-12-10): work the gap findings.
- 2026-12-11: Backlog -> Doing. Criteria at claim: 21ef36b2 5bd285f8 7b63d58c b3c1de1b 6c9208fe 878295df 24baafb2 1fd5de8c 28346828.
- 2026-12-11: Doing -> Done. Already fixed: re-measured on Windows against the 8.23.0 tests/data; no code change.
