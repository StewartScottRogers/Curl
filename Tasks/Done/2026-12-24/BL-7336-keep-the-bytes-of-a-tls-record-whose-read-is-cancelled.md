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
completed: 2026-12-24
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
- [x] The report's `--cacert` command succeeds in at least 100 runs in a row.
- [x] A focused unit test in each changed library's own `.UnitTests` project fails before the fix and passes after it (ADR-0482).
- [x] The built Curl is run against a local server the way the report does, after the last code change, on Windows and Linux.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- The open question about heavy load, settled on 2026-12-24, 18:42 to 19:06, on Windows: the same three-way series beside the other lanes' work, 120 runs each, `-m 120`, surl's default limits. `--cacert` 119 succeeded, `-k` 119, direct 120;
  three runs of each took more than 20 s, all at 89% load or more. Both failures are in the proxy's log as `no handshake within the head timeout of 30 s`. So `--cacert` fails no more often than the controls, and there is no sign
  of a second fault.

- Fixed in 22d86334be. Cause: both record layers held a partly read record in local variables, so a cancelled read dropped it and the next one began inside the record. `TlsRecordReader` now keeps what has arrived, for
  TLS 1.2 and TLS 1.3. The same fault was in `HandBuiltTlsConnection` (the Schannel build with `-v`): a read cancelled while it took in the next record threw away the data it had already copied; it now returns that data.
- Reproduced before the fix with surl v0.4.0-preview.32 on this computer: 5 of 24 runs failed on Windows and 8 of 40 on Linux, all exit 56 with `The client sent the TLS alert UnexpectedMessage.`
- Criteria 1 and 4: `CancelledRecordReadTests` in `Curl.Tls.UnitTests` cancels a read before a record, inside its header, between header and body, and inside its body, over TLS 1.2 and TLS 1.3;
  `ReadAsync_HandBuiltCancelledWhileTakingInTheNextRecord_ReturnsTheDataAlreadyRead` in `FitnessStd343Tests` covers the second fault. All ten failed before the fix and pass after it.
- Criterion 2, shown safe by reading: `CapsuleDatagramChannel` and `DatagramCapsuleReader`, the MASQUE UDP and IP channels and `MasqueTunnelStream` keep partial data in fields; `Http2ProxyTunnelConnection` reads in one shared
  task that a cancelled caller does not cancel; the SOCKS5, plain UDP, migrating and WireGuard channels receive whole datagrams. `SslStreamConnection` relies on `SslStream` keeping a partial frame, which was not tested here.
  Three rare cases where the cancel falls while a read is answering the server are in BL-7353.
- Criterion 6: the full check on the commit's code gave Curl.Tls and Curl.Networking 100% line and branch coverage and no failing member; Windows and Linux unit tests passed.
- Criterion 3: 120 `--cacert` runs in a row succeeded on Windows and 110 in a row on Linux, without a time limit of surl's changed and with `-m 120` in place of the report's no limit. The Windows series alternated each run with
  the same command with `-k` and with a direct `--http3-only` GET:

  | Windows, 24 December, 16:55 to 17:12 | Runs | Succeeded | Median | Slowest |
  | --- | --- | --- | --- | --- |
  | `--cacert` through the proxy | 120 | 120 | 2.7 s | 17.6 s |
  | `-k` through the proxy | 120 | 120 | 2.1 s | 7.5 s |
  | direct, no proxy | 120 | 120 | 2.0 s | 8.6 s |

  The computer's mean load was 33%, with 100% at times.
- Criterion 5: those runs used the build of 22d86334be's code; the only later change to code was in a DNS test file.
- Earlier runs with the fix, while the computer was much busier, did not all succeed; none failed with the alert. In 280 Windows runs with `-m 20` five timed out and two ended with exit 7; in 120 with `-m 120` one ended with
  exit 56 after a handshake of 57 s, where surl gives up after 30 s. Two of 120 on Linux ended with exit 7. The exit 7 runs fit a proxy that was not listening yet, since none came back once the script waited for it. The one
  timeout that was timed fell at 100% load, and the direct GET right after it took 28 s. That points to the computer, but no control run timed out, so a second fault that shows only under heavy load is not ruled out.
- A further 150 Windows runs in a row succeeded with surl started with `--head-timeout 600`, not its default, so they do not count for criterion 3.

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: cd83b398 817ffd2a 8a709575 342a5f31 24bacccb c271975f.
- 2026-12-24: Doing -> Done. CI run 51688091782 passed
