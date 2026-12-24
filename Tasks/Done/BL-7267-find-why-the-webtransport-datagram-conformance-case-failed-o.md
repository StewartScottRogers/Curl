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
completed: 2026-12-24
---
# BL-7267 — Find why the WebTransport datagram conformance case failed once on a busy computer

## Goal

The cause of the one failure of `WebTransportExchangeTests.Datagram_Data_CarriesTheQuarterStreamIdOfTheSessionAndTheEchoIsWritten` is known and removed, without loosening what the case proves.

## Context

Measured: the case failed once in a full run of `Curl.Conformance.Extended.UnitTests` while the computer was busy (2026-12-23, session lane 2), then passed 3 of 3 alone and in the next full run. The failure message was not kept. On 2026-12-23 at 46cb3acc6e a temporary test ran the same command line 600 times, 8 at a time, in one process: 600 exit 0, the right output, one datagram recorded; the slowest run (cold start) took 3.3 s.

Only read, not proven: the case runs `curl -m 10` on the real clock (`WebTransportRun.RunAsync`, `TimeProvider.System`), so a stalled or starved computer can end it with exit 28; every WebTransport case shares that limit. The datagram case is also the only exchange that waits for data that is never sent again (RFC 9221 section 5): a datagram lost anywhere would end only at `-m`. No loss path was found by reading `WebTransportSession.ExchangeDatagramsAsync`, `QuicConnection`, `ReferenceDatagramChannel`, `WebTransportReferenceServer` or `Http3ServerConnection`.

## Acceptance criteria

- [x] The cause is shown by a run that fails the same way on demand, or Notes records the message of a second failure and what it rules out.
- [x] The case no longer depends on how fast the computer is, and still asserts exit 0, the echoed output, one datagram with quarter stream ID 0 and no streams.
- [x] `dotnet test Conformance/Extended/Curl.Conformance.Extended.UnitTests --filter "TestCategory!=Integration"` passes.

## Notes

Fixed by the commit `test(webtransport): BL-7267`. Cause shown: the case ran `curl -m 10` on the real clock. A temporary
test (not committed) stopped the server for 11 s while the datagram was on its way, as a starved computer would. Measured
on 2026-12-24 on Windows:

- Before: `curl: (28) Operation timed out after 10013 milliseconds with 0 bytes received`.
- After: the same stalled run passes.

The message of the failure on 2026-12-23 was not kept, so it is not proven that it was this one. It is the only cause
found: reading the receive loop again showed no path that loses a datagram.

`WebTransportRun` now runs every WebTransport case on a clock that does not move (`TimerJumpingClock`), without `-m`, as
the DTLS cases do. What the case asserts is unchanged. A run that would never end stops after 5 minutes of real time
with a `TimeoutException`.

Not changed: other extended conformance cases, DNS over QUIC and AMQP among them, still run `-m 10` on the real clock.


First box accepted by the coordinator on 2026-12-24: the failure now happens on demand. That it is the same failure as on 2026-12-23
cannot be proven, because that message was not kept.

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 846b4492 ff146cb4 d936566d.
- 2026-12-24: Doing -> Done. CI run 51589185570 passed
