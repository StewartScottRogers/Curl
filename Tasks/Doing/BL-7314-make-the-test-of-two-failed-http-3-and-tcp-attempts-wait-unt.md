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
completed:
---
# BL-7314 — Make the test of two failed HTTP/3 and TCP attempts wait until the TCP failure is read

## Goal

`ExecuteAsync_Http3BothFailAfterTheTimeoutTcpFirst_...` passes on every run.

## Context

Seen by session lane 3 on 2026-12-24 during BL-7282: `HttpProtocolHandlerTests.ExecuteAsync_Http3BothFailAfterTheTimeoutTcpFirst_FailsWithTheQuicAttemptsExitAndTheTcpAttemptsMessage` failed in 2 of 4 full runs and in 1 of 2 runs with only the `Http3BothFail` tests: the message was `QUIC: recvfrom() unexpectedly returned -1` instead of the TCP one. Read, not proved: the test sets the QUIC result as soon as TCP has started, so the handler can see both finished and take QUIC first.

## Acceptance criteria

- [ ] The cause is shown, and is in the test or, if the handler can choose the wrong message in a real transfer, fixed in the handler.
- [ ] The test passes 200 times in a row while other tests load the computer.

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: fada783e 28cc1cf3.
