---
id: BL-6846
title: Close GF-0147: An RTSP request with a body and CURLOPT_CRLF is sent instead of failing with CURLE_UPLOAD_FAILED
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Original.Protocol.Rtsp.UnitLibrary, Curl.Original.Protocol.Rtsp.UnitTests, Curl.Conformance.LibTest.UnitLibrary, Curl.Conformance.LibTest.UnitTests]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6846 — Close GF-0147: An RTSP request with a body and CURLOPT_CRLF is sent instead of failing with CURLE_UPLOAD_FAILED

## Goal

Curl behaves as curl 8.24.0 does for every item of gap finding GF-0147 (An RTSP request with a body and CURLOPT_CRLF is sent instead of failing with CURLE_UPLOAD_FAILED), so a later gap analysis measures each of `behaviour:test2622` as `match`.

## Context

- Finding: GF-0147, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: High. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `behaviour:test2622`.
- Targeted curl version: 8.24.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.24.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

test2622 (lib568 with the argument 'crlf', an ANNOUNCE upload): expected 'upstream test2622 passes', actual '<verify><errorcode>: expected exit code 25, got 52'. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- "$env:LOCALAPPDATA/Curl/gap/upstream/8.24.0/tests/data" "$env:TEMP/raw.json" 2622

Suggestion, copied from the finding:

Two changes are needed. First, in Curl.Original.Protocol.Rtsp.UnitLibrary, fail a request whose body is longer than 0 bytes with exit 25 and 'Cannot do CRLF conversions on upload' when ITransferContext.ConvertLineEndings is set, before sending it, as curl 8.24.0's lib/rtsp.c does. RtspProtocolHandler, just after RtspRequestPlan.WithUploadAsync, is the place. Second, the port of lib568 (Lib568.cs in Curl.Conformance.LibTest.UnitLibrary) never reads the third argument; 8.24.0's lib568.c sets CURLOPT_CRLF to 1 on the first ANNOUNCE when it is 'crlf'. Without that the case cannot pass.

## Acceptance criteria

- [x] `behaviour:test2622`: Curl answers what curl 8.24.0 answers, `upstream test2622 passes`, so the item measures `match`.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

- RTSP handler refuses a request with a body longer than 0 bytes while ConvertLineEndings is set: exit 25, 'Cannot do CRLF conversions on upload', before sending (last in RequestRefusal, as rtsp_do). Lib568 now sets CURLOPT_CRLF when argument 3 is 'crlf'. Ratchet: test2622 added. No option changed, so --ai-help is unaffected.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: e84eaa08 1fd5de8c 28346828.
- 2026-12-16: Doing -> Done. An RTSP request with a body and CURLOPT_CRLF fails with 25 as curl 8.24.0; lib568 sets CRLF; test2622 in the ratchet
