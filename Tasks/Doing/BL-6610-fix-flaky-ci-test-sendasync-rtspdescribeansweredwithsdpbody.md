---
id: BL-6610
title: Fix flaky CI test SendAsync_RtspDescribeAnsweredWithSdpBody: Info.ResponseCode 0 on Linux
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitTests/RtspResponseThroughCurlApiTests.cs, Transfer/Engine/Curl.Engine.UnitLibrary, Hosts/Api/Curl.Api/Messages]
requirement: none
created: 2026-12-10
completed:
---
# BL-6610 — Fix flaky CI test SendAsync_RtspDescribeAnsweredWithSdpBody: Info.ResponseCode 0 on Linux

## Goal

An RTSP answer through `Curl.Api` reports `Info.ResponseCode` 200 every time, and `RtspResponseThroughCurlApiTests` passes reliably on every platform.

## Context

BL-6609 (commit `4ed122b8fc`) added `Curl.Engine.RtspResponseThroughCurlApiTests.SendAsync_RtspDescribeAnsweredWithSdpBody_ReportsStatusReasonBodyAndInfoWithoutAStatusLineHeader`. CI run 48480112283 failed it on `Build and test (ubuntu-latest)` and on `Quality gates shard 1 of 3 (windows-latest)`, with "Assertion failed. Expected values to be equal. expected: 200". BL-6609's agent also saw a single unexplained Engine failure locally that passed on rerun. Its Notes say `Info.ResponseCode` is set live from `TransferHeaderStore` when the body starts, before the transfer ends and the final report replaces `Info`. That ordering looks like a race between the live `Info` and the final report. Find which assertion fails and why. If the product can return `Info.ResponseCode` 0 for an RTSP answer, that is a real bug for Surly (task 0371 waits on this fix), so fix the product rather than loosen the test. Check whether HTTP answers can hit the same race.

## Acceptance criteria

- [ ] The Notes name the assertion that failed and the cause of the intermittent result.
- [ ] The cause is fixed in product code if the product can report a wrong value, or in the test if only the test was wrong; the test's assertions are not weakened.
- [ ] The RTSP tests in `RtspResponseThroughCurlApiTests` pass 50 runs in a row on Windows, under load (for example with a second `dotnet test` of a large project running at the same time).
- [ ] `dotnet build` is clean, the fast tests of `Curl.Engine.UnitTests` and `Curl.Api.UnitTests` pass, and `Measure-CodeQuality.ps1` reports 0 failing members for every library changed.

## Notes

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 1a6c85b2 91dd896a 396704ac 8bee08c4.
