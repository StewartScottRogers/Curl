---
id: BL-7736
title: Hold the DNS over QUIC late acknowledgement test to an injected clock
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/DnsQuery/Curl.Extended.Protocol.DnsQuery.UnitTests]
requirement: none
created: 2027-01-01
completed: 2027-01-02
---
# BL-7736 — Hold the DNS over QUIC late acknowledgement test to an injected clock

## Goal

`ExchangeAsync_TheQueryIsResentBecauseItsAcknowledgementIsLate_TheServerIsAskedOnce` gives the same result however slow the computer is.

## Context

Failed once on 2027-01-01 with `ERR_IDLE_CLOSE` after 53 s, in a run where every suite was far slower than usual; it then passed four times in a row. That load caused it is likely, not proven. BL-7610 looked at the same test before. It runs on the system clock.

## Acceptance criteria

- [x] The test runs on an injected `TimeProvider` and no longer depends on real time.

## Notes

- Commit cb94bfaa24.

- The test now runs the transfer on `ManualTimerTimeProvider` (linked from `Curl.Quic.UnitTests`) and moves the clock only until the query is resent, so the idle timeout is never reached. DnsQuery unit tests 321 passed, 8 skipped; the test passed 3 more times alone.

## Log

- 2027-01-01: Created.
- 2027-01-02: Backlog -> Doing. Criteria at claim: 91f8845c.
- 2027-01-02: Doing -> Done. CI run 53285970645 passed
