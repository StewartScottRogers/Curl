---
id: GF-0147
title: An RTSP request with a body and CURLOPT_CRLF is sent instead of failing with CURLE_UPLOAD_FAILED
area: behaviour
platform: windows
key: behaviour:rtsp-upload-with-crlf-not-refused
severity: High
status: closed
scope: target
introduced-in:
opened: 2026-12-16_1923
closed: 2026-12-17_1320
regression: false
items: [behaviour:test2622]
touches: [Curl.Original.Protocol.Rtsp.UnitLibrary, Curl.Original.Protocol.Rtsp.UnitTests, Curl.Conformance.LibTest.UnitLibrary, Curl.Conformance.LibTest.UnitTests]
task: BL-6846
tasks: [BL-6846]
---
# GF-0147 - An RTSP request with a body and CURLOPT_CRLF is sent instead of failing with CURLE_UPLOAD_FAILED

## Summary

Curl differs from upstream curl in behaviour: An RTSP request with a body and CURLOPT_CRLF is sent instead of failing with CURLE_UPLOAD_FAILED.

## Evidence

test2622 (lib568 with the argument 'crlf', an ANNOUNCE upload): expected 'upstream test2622 passes', actual '<verify><errorcode>: expected exit code 25, got 52'. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- "$env:LOCALAPPDATA/Curl/gap/upstream/8.24.0/tests/data" "$env:TEMP/raw.json" 2622

## Suggestion

Two changes are needed. First, in Curl.Original.Protocol.Rtsp.UnitLibrary, fail a request whose body is longer than 0 bytes with exit 25 and 'Cannot do CRLF conversions on upload' when ITransferContext.ConvertLineEndings is set, before sending it, as curl 8.24.0's lib/rtsp.c does. RtspProtocolHandler, just after RtspRequestPlan.WithUploadAsync, is the place. Second, the port of lib568 (Lib568.cs in Curl.Conformance.LibTest.UnitLibrary) never reads the third argument; 8.24.0's lib568.c sets CURLOPT_CRLF to 1 on the first ANNOUNCE when it is 'crlf'. Without that the case cannot pass.

## Measurements

- 2026-12-16_1923: 1 of 1 items are gaps.
- 2026-12-17_1320: 0 of 1 items are gaps.
- 2026-12-18_1134: 0 of 1 items are gaps.
- 2026-12-18_2049: 0 of 1 items are gaps.
- 2026-12-28_2044: 0 of 1 items are gaps.
- 2026-12-31_0906: 0 of 1 items are gaps.

## Log

- 2026-12-16_1923: Opened by gap-behaviour.
- 2026-12-16_2109: Filed BL-6846.
- 2026-12-17_1320: Closed: run 2026-12-17_1320 measured every item as match or excluded on windows.
