---
id: BL-6610
title: Fix flaky CI test SendAsync_RtspDescribeAnsweredWithSdpBody: Info.ResponseCode 0 on Linux
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitTests/RtspResponseThroughCurlApiTests.cs, Transfer/Engine/Curl.Engine.UnitTests/TransferHeaderStoreTests.cs, Transfer/Engine/Curl.Engine.UnitTests/ManagedEasyTransferTests.RtspLiveInfo.cs, Transfer/Engine/Curl.Engine.UnitLibrary, Hosts/Api/Curl.Api/Messages]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6610 — Fix flaky CI test SendAsync_RtspDescribeAnsweredWithSdpBody: Info.ResponseCode 0 on Linux

## Goal

An RTSP answer through `Curl.Api` reports `Info.ResponseCode` 200 every time, and `RtspResponseThroughCurlApiTests` passes reliably on every platform.

## Context

BL-6609 (commit `4ed122b8fc`) added `Curl.Engine.RtspResponseThroughCurlApiTests.SendAsync_RtspDescribeAnsweredWithSdpBody_ReportsStatusReasonBodyAndInfoWithoutAStatusLineHeader`. CI run 48480112283 failed it on `Build and test (ubuntu-latest)` and on `Quality gates shard 1 of 3 (windows-latest)`, with "Assertion failed. Expected values to be equal. expected: 200". BL-6609's agent also saw a single unexplained Engine failure locally that passed on rerun. Its Notes say `Info.ResponseCode` is set live from `TransferHeaderStore` when the body starts, before the transfer ends and the final report replaces `Info`. That ordering looks like a race between the live `Info` and the final report. Find which assertion fails and why. If the product can return `Info.ResponseCode` 0 for an RTSP answer, that is a real bug for Surly (task 0371 waits on this fix), so fix the product rather than loosen the test. Check whether HTTP answers can hit the same race.

## Acceptance criteria

- [x] The Notes name the assertion that failed and the cause of the intermittent result.
- [x] The cause is fixed in product code if the product can report a wrong value, or in the test if only the test was wrong; the test's assertions are not weakened.
- [x] The RTSP tests in `RtspResponseThroughCurlApiTests` pass 50 runs in a row on Windows, under load (for example with a second `dotnet test` of a large project running at the same time).
- [x] `dotnet build` is clean, the fast tests of `Curl.Engine.UnitTests` and `Curl.Api.UnitTests` pass, and `Measure-CodeQuality.ps1` reports 0 failing members for every library changed.

## Notes

- Failing assertion: `Assert.AreEqual(200L, response.Info.ResponseCode)` (RtspResponseThroughCurlApiTests.cs line 32), actual 0, in CI run 48480112283 on ubuntu-latest and Windows quality shard 1. StatusCode and ReasonPhrase (from Curl.Api's header collector) were already 200 and OK.
- Cause (a product bug, not a test race): the engine never recorded an RTSP transfer's header lines. `ManagedEasyTransfer.Context` routed only `http`, `https`, `ws` and `wss` header output through `HeaderRecordingStream` into `TransferHeaderStore`, so BL-6609's `RTSP/` status-line parsing there never ran for RTSP and `ShowResponseHeadOnInfo` never put the live response code on `Info`. `CurlClient.SendAsync` returns as soon as the body starts and reads `easy.Info` then: when the perform thread had already finished, `Info` was the final report's (200); when the body start won the race, `Info` was still the fresh one set at perform start (ResponseCode 0, ContentLengthDownload -1, TotalTime 0). A temporary in-process stress test (3000 DESCRIBEs, 16 in parallel) reproduced it 1880 times in 3000 before the fix and 0 after; a test reading `Info` from the write callback showed `(0, -1)` at the body before the fix. A Surly caller of `Curl.Api` (or a libcurl caller reading `CURLINFO_RESPONSE_CODE` from its write callback) could get 0.
- Fix: `HeaderStoreFor` records an RTSP transfer's header lines too, with the new `TransferHeaderStore.KeepsHeaders` off, so its status, `Content-Length` and times reach `Info` as its head is read (libcurl's RTSP parses its head with HTTP's code) while the header API still answers `NoHeaders` for it (libcurl's `Curl_headers_init` collects headers for the HTTP family only). `Clear` turns `KeepsHeaders` back on at every perform's start. Tests: `ManagedEasyTransferTests.PerformAsync_RtspDescribeBodyArrives_InfoAlreadyHasTheStatusAndContentLengthAndTheHeaderApiHasNoHeaders` (fails with `(0, -1)` without the fix) and three `TransferHeaderStoreTests`. The test's assertions are unchanged.
- HTTP: not affected. Its header lines already went through `TransferHeaderStore`, which sets the live `Info.ResponseCode` before the body is written, and the final report carries the same code; the same stress test over `http://` passed 3000 of 3000 before the fix.
- Loop: `RtspResponseThroughCurlApiTests` passed 50 `dotnet test` runs in a row on Windows while a second process looped `dotnet test` of Curl.Conformance.UnitTests.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 1a6c85b2 91dd896a 396704ac 8bee08c4.
- 2026-12-10: Doing -> Done. RTSP header lines now recorded (head only, not kept for the header API) so Info.ResponseCode is live before the body; 50/50 under load
