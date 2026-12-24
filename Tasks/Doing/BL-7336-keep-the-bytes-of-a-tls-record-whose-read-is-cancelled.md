---
id: BL-7336
title: Keep the bytes of a TLS record whose read is cancelled
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Security/Tls/Curl.Tls.UnitLibrary/Tls13RecordLayer.cs]
requirement: none
created: 2026-12-24
completed:
---
# BL-7336 — Keep the bytes of a TLS record whose read is cancelled

## Goal

HTTP/3 through `--masque` with a checked certificate succeeds every time: a cancelled TLS read loses nothing.

## Context

Surly's report of 2026-12-24 against v0.4.0-preview.31: `Documentation/Bug-Reports/2026-12-24T0844-Curl-bug-report.md` in the Surly repository, number 2, and Surl's message of the same day.
Reported, not measured here: with `--cacert` 16 of 64 runs failed with `curl: (56) QUIC: the datagram channel failed: The client sent the TLS alert UnexpectedMessage.` or a timeout; with `-k` 0 of 20.

Read in the code: `QuicConnection.ReceiveOrTimeOutAsync` cancels the pending `channel.ReceiveAsync` when a timer is due or a stream change wakes the loop, and goes on using the channel. Under `--masque` over HTTP/1.1 the channel is a TLS stream, and `Tls13RecordLayer.ReceiveAsync` holds a partly read header or body in local variables, so a cancel drops those bytes and the next read starts inside a record.

## Acceptance criteria

- [x] A read cancelled inside a record header, and one cancelled inside a record body, are each followed by a read that returns the whole record.
- [x] TLS 1.2 reads, and every other channel or framing layer the QUIC loop can cancel (capsules, HTTP/2 tunnels), are checked for the same loss and fixed or shown safe in Notes.
- [ ] The report's `--cacert` command succeeds in at least 100 runs in a row.
- [x] A focused unit test in each changed library's own `.UnitTests` project fails before the fix and passes after it (ADR-0482).
- [ ] The built Curl is run against a local server the way the report does, after the last code change, on Windows and Linux.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Fixed in 22d86334be. Cause: both record layers held a partly read record in local variables, so a cancelled read dropped it and the next one began inside the record. `TlsRecordReader` now keeps what has arrived, for
  TLS 1.2 and TLS 1.3. The same fault was in `HandBuiltTlsConnection` (the Schannel build with `-v`): a read cancelled while it took in the next record threw away the data it had already copied; it now returns that data.
- Reproduced before the fix with surl v0.4.0-preview.32 on this computer: 5 of 24 runs failed on Windows and 8 of 40 on Linux, all exit 56 with `The client sent the TLS alert UnexpectedMessage.`
- Criteria 1 and 4: `CancelledRecordReadTests` in `Curl.Tls.UnitTests` cancels a read before a record, inside its header, between header and body, and inside its body, over TLS 1.2 and TLS 1.3;
  `ReadAsync_HandBuiltCancelledWhileTakingInTheNextRecord_ReturnsTheDataAlreadyRead` in `FitnessStd343Tests` covers the second fault. All ten failed before the fix and pass after it.
- Criterion 2, shown safe by reading: `CapsuleDatagramChannel` and `DatagramCapsuleReader`, the MASQUE UDP and IP channels and `MasqueTunnelStream` keep partial data in fields; `Http2ProxyTunnelConnection` reads in one shared
  task that a cancelled caller does not cancel; the SOCKS5, plain UDP, migrating and WireGuard channels receive whole datagrams. `SslStreamConnection` relies on `SslStream` keeping a partial frame, which was not tested here.
  Three rare cases where the cancel falls while a read is answering the server are in BL-7353.
- Criterion 6: the full check on the commit's code gave Curl.Tls and Curl.Networking 100% line and branch coverage and no failing member; Windows and Linux unit tests passed.
- Criterion 3 is open: the alert has not come back in any run with the fix, but on a very busy computer some Windows runs ended with a timeout. A series with controls is under way.

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: cd83b398 817ffd2a 8a709575 342a5f31 24bacccb c271975f.
