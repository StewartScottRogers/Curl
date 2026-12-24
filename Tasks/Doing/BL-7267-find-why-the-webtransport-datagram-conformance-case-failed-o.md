---
id: BL-7267
title: Find why the WebTransport datagram conformance case failed once on a busy computer
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Conformance/Extended/Curl.Conformance.Extended.UnitTests/WebTransport]
requirement: none
created: 2026-12-23
completed:
---
# BL-7267 — Find why the WebTransport datagram conformance case failed once on a busy computer

## Goal

The cause of the one failure of `WebTransportExchangeTests.Datagram_Data_CarriesTheQuarterStreamIdOfTheSessionAndTheEchoIsWritten` is known and removed, without loosening what the case proves.

## Context

Measured: the case failed once in a full run of `Curl.Conformance.Extended.UnitTests` while the computer was busy (2026-12-23, session lane 2), then passed 3 of 3 alone and in the next full run. The failure message was not kept. On 2026-12-23 at 46cb3acc6e a temporary test ran the same command line 600 times, 8 at a time, in one process: 600 exit 0, the right output, one datagram recorded; the slowest run (cold start) took 3.3 s.

Only read, not proven: the case runs `curl -m 10` on the real clock (`WebTransportRun.RunAsync`, `TimeProvider.System`), so a stalled or starved computer can end it with exit 28; every WebTransport case shares that limit. The datagram case is also the only exchange that waits for data that is never sent again (RFC 9221 section 5): a datagram lost anywhere would end only at `-m`. No loss path was found by reading `WebTransportSession.ExchangeDatagramsAsync`, `QuicConnection`, `ReferenceDatagramChannel`, `WebTransportReferenceServer` or `Http3ServerConnection`.

## Acceptance criteria

- [ ] The cause is shown by a run that fails the same way on demand, or Notes records the message of a second failure and what it rules out.
- [ ] The case no longer depends on how fast the computer is, and still asserts exit 0, the echoed output, one datagram with quarter stream ID 0 and no streams.
- [ ] `dotnet test Conformance/Extended/Curl.Conformance.Extended.UnitTests --filter "TestCategory!=Integration"` passes.

## Notes


## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 846b4492 ff146cb4 d936566d.
