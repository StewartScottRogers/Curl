---
id: BL-6170
title: Fix flaky test RunAsync_ThreeUrlsToOneOrigin_CarriesThemOnStreamsOneThreeAndFiveOfOneConnection
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Console.UnitTests/CurlCommandRunnerHttp2MultiplexingTests.cs, Curl.Original.Protocol.Http.UnitLibrary/Http2Session.cs, Curl.Original.Protocol.Http.UnitTests/Http2SessionTests.cs]
requirement: none
created: 2026-11-29
completed: 2026-11-29
---
# BL-6170 — Fix flaky test RunAsync_ThreeUrlsToOneOrigin_CarriesThemOnStreamsOneThreeAndFiveOfOneConnection

## Goal

The test passes however the machine schedules it.

## Context

On 2026-11-29 (BL-6162, lane 2, other lanes building) it failed after 1 minute in one
`dotnet test Curl.Console.UnitTests` run, having passed in the solution's fast tests just before;
alone it passes in under a second.

## Acceptance criteria

- [x] The cause of the failure is named under Notes.
- [x] The test waits for every event it needs rather than relying on timing or scheduling order.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- Cause: a race in `Http2Session.ReceiveAsync`, not in the test. A stream that found its inbox empty then began a read of the connection outside the frame lock. Another stream could read this stream's response in between and queue it in the inbox; the read then waited for bytes the server never sends, so the transfer hung until the test's 60-second limit. The window is a few instructions wide, so it needs a loaded machine. `Http2SessionTests.ReceiveAsync_WhenTheReceiverWasHandedItsFrameAndNoMoreArrives_ReturnsWithoutReading` reproduces that state and failed before the fix. Real transfers under `-Z` could hang the same way.
- Fix: the read is begun or joined holding the frame lock, after checking the stream was handed nothing (`BeginReadTowardsNextFrame`). The wait for a free stream place (`StartStreamAsync`) had the same gap and is closed the same way.
- The test file is unchanged: it already waits for the events it controls (the connection opened, three streams opened), and with the product fix no order of the transfers' reads after the release can stall it.
- Touches widened to `Http2Session.cs` and `Http2SessionTests.cs`; no other task in Doing on origin/work/dark-factory named them. No ADR: a bug fix with no behaviour decision.
- Left out: an upload waiting for a WINDOW_UPDATE has a like gap, filed as BL-6173.
- Checked: build 0 warnings; fast tests 59657 passed, 366 skipped; Measure-CodeQuality for the HTTP library 0 failing members; format clean on the changed files. The change is platform-neutral (in-memory fakes only).

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: 63cc3328 66dafef6 3d836d5e.
- 2026-11-29: Doing -> Done. HTTP/2 streams sharing a connection no longer hang when another stream reads their frame first, so the multiplexing test no longer depends on scheduling
