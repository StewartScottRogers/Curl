---
id: BL-7314
title: Make the test of two failed HTTP/3 and TCP attempts wait until the TCP failure is read
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/HttpProtocolHandlerTests.Http3Race.cs]
requirement: none
created: 2026-12-24
completed: 2026-12-24
---
# BL-7314 — Make the test of two failed HTTP/3 and TCP attempts wait until the TCP failure is read

## Goal

`ExecuteAsync_Http3BothFailAfterTheTimeoutTcpFirst_...` passes on every run.

## Context

Seen by session lane 3 on 2026-12-24 during BL-7282: `HttpProtocolHandlerTests.ExecuteAsync_Http3BothFailAfterTheTimeoutTcpFirst_FailsWithTheQuicAttemptsExitAndTheTcpAttemptsMessage` failed in 2 of 4 full runs and in 1 of 2 runs with only the `Http3BothFail` tests: the message was `QUIC: recvfrom() unexpectedly returned -1` instead of the TCP one. Read, not proved: the test sets the QUIC result as soon as TCP has started, so the handler can see both finished and take QUIC first.

## Acceptance criteria

- [x] The cause is shown, and is in the test or, if the handler can choose the wrong message in a real transfer, fixed in the handler.
- [x] The test passes 200 times in a row while other tests load the computer.

## Notes

- Done in 9b6cea592c, waiting on CI. The cause is in the test, shown by a 100 ms pause after the fake's "TCP started" signal: the old test then failed with the QUIC message.
  The test failed QUIC on that signal, before the handler waited on both attempts, and `Task.WhenAny` gives the first of two that have ended. A real transfer meets it only
  when both attempts fail before the handler looks, which the handler counts as QUIC failing first; it does what it did.
- The order is now tested on `DecideTheRaceAsync` with both attempts pending, and the message on `AfterQuicFailed`; both became `internal` for it. The whole-transfer test no longer checks the message.
- 200 runs of the 9 tests passed while four full runs of the project looped beside them. Http tests: 3482 passed on Linux; `Measure-CodeQuality.ps1` on the library: 0 failing members.
## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: fada783e 28cc1cf3.
- 2026-12-24: Doing -> Done. CI run 51623940485 passed
