---
id: BL-7736
title: Hold the DNS over QUIC late acknowledgement test to an injected clock
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/DnsQuery/Curl.Extended.Protocol.DnsQuery.UnitTests/Transport/Quic/DnsQuicTransportTests.cs]
requirement: none
created: 2027-01-01
completed:
---
# BL-7736 — Hold the DNS over QUIC late acknowledgement test to an injected clock

## Goal

`ExchangeAsync_TheQueryIsResentBecauseItsAcknowledgementIsLate_TheServerIsAskedOnce` gives the same result however slow the computer is.

## Context

Failed once on 2027-01-01 with `ERR_IDLE_CLOSE` after 53 s, in a run where every suite was far slower than usual; it then passed four times in a row. That load caused it is likely, not proven. BL-7610 looked at the same test before. It runs on the system clock.

## Acceptance criteria

- [ ] The test runs on an injected `TimeProvider` and no longer depends on real time.

## Notes

## Log

- 2027-01-01: Created.
