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
completed:
---
# BL-7610 — Find why two DNS over QUIC tests failed once under load

## Goal

The DNS over QUIC tests pass on a busy computer as they do on an idle one.

## Context

Seen once by lane 1 on 2026-12-29 during a full local run beside other work: `DnsQuicTransportTests.ExchangeAsync_Rfc9250Section4_2_SendsTheQueryOnAClientBidirectionalStreamWithMessageId0AndFin` and `DnsQuicCertificateCheckTests.ExchangeAsync_EveryCheckLetsTheChainStand_SendsTheQuery` failed. Both passed alone and in later full runs. The failure text was not kept, so load as the cause is a guess.

## Acceptance criteria

- [ ] The failure is reproduced under load, or the tests' and the transport's waits on real time are read through, and the cause is named in Notes.
- [ ] The cause is removed without a retry or a longer limit; if it is in the transport, a focused unit test pins it.
- [ ] Both tests pass 50 times in a row under the same load.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 98ef8790 ed0e0805 a45b8440 c271975f efc6e1b7.
