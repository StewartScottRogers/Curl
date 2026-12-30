---
id: BL-7610
title: Find why two DNS over QUIC tests failed once under load
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Extended/Protocols/DnsQuery/Curl.Extended.Protocol.DnsQuery.UnitTests]
requirement: none
created: 2026-12-29
completed: 2026-12-29
---
# BL-7610 — Find why two DNS over QUIC tests failed once under load

## Goal

The DNS over QUIC tests pass on a busy computer as they do on an idle one.

## Context

Seen once by lane 1 on 2026-12-29 during a full local run beside other work: `DnsQuicTransportTests.ExchangeAsync_Rfc9250Section4_2_SendsTheQueryOnAClientBidirectionalStreamWithMessageId0AndFin` and `DnsQuicCertificateCheckTests.ExchangeAsync_EveryCheckLetsTheChainStand_SendsTheQuery` failed. Both passed alone and in later full runs. The failure text was not kept, so load as the cause is a guess.

## Acceptance criteria

- [x] The failure is reproduced under load, or the tests' and the transport's waits on real time are read through, and the cause is named in Notes.
- [x] The cause is removed without a retry or a longer limit; if it is in the transport, a focused unit test pins it.
- [x] Both tests pass 50 times in a row under the same load.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Cause: the tests run on `TimeProvider.System`, so the client's loss detection timer is real. When the server's acknowledgement is not read before the probe timeout, as on a busy computer, the client resends the query's STREAM frame, as QUIC should. `DoqTestChannel` handed every FIN frame to the server as a new query, so `channel.Queries` held two and the `Single()` and `HasCount(1)` of the two tests failed.
- The transport is not at fault. The handshake's 10-second limit and the idle timeout were read and are far from what these in-memory tests take.
- Reproduced without load: with the answers held back until the query is resent, the old channel counted 2 queries.
- Fix, in the test channel only: a stream's query is answered and counted once. `ExchangeAsync_TheQueryIsResentBecauseItsAcknowledgementIsLate_TheServerIsAskedOnce` pins it.
- Load: one busy loop a processor (32) beside the other lanes; the two tests and the new one passed 50 of 50.
- The original failure text was not kept, so that this was that failure is inferred: it is the one assertion the two tests share.
- No library changed, so `Measure-CodeQuality.ps1` was not run.

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 98ef8790 ed0e0805 a45b8440 c271975f efc6e1b7.
- 2026-12-29: Doing -> Done. CI run 52647987288 passed
