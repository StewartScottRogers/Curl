---
id: BL-7332
title: Name the --connect-to destination in the message of a failed HTTP/3 connect
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary]
requirement: none
created: 2026-12-24
completed: 2026-12-25
---
# BL-7332 — Name the --connect-to destination in the message of a failed HTTP/3 connect

## Goal

With `--connect-to`, a failed HTTP/3 connect says `via <host>:<port>` as curl does.

## Context

Measured by session lane 4 on 2026-12-24 on Windows with curl 8.24.0, `--http3-only --connect-to ::127.0.0.1:` and a server certificate the CA file does not sign. curl: `curl: (60) Failed to connect to srv:4415 via 127.0.0.1:4415 after 5 ms: SSL peer certificate or SSH remote key was not OK`. Curl leaves out `via 127.0.0.1:4415`. curl on Linux (OpenSSL 4.1.1) names it too. Over TCP a refused connect names it in both.

## Acceptance criteria

- [x] A unit test pins the text for a refused server certificate and for a failed QUIC connect, with and without `--connect-to`.
- [x] The built Curl prints curl's text for the measured command.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Done by session lane 4 in commit f4c952e243.

- **Cause.** `QuicDialer` built the line from the target alone. `QuicDialRequest` now knows whether the destination is mapped, and words the start of the line for each of the three places that write it.
- **Measured** with curl 8.24.0 and the built Curl against Caddy, `--http3-only`: on Linux 12 command lines (a refused certificate, a closed port and a `--interface` that does not exist, with no `--connect-to`, with `::<host>:`, with a full entry, with an IPv6 address and with a name of two addresses), on Windows four. Every `via` is the same. The rest of the output differs once: with `--interface bogus0 -m 8` curl on Linux gives exit 28, because it needs about 9 seconds to give the name up; with `-m 30` it gives exit 45 with the same text as Curl.
- **An alternative service** is named after `via` too, by both, measured with `--alt-svc` on Linux.
- **Left as it was:** the line for a failure inside a CONNECT-UDP tunnel, BL-7394. Also filed: BL-7393, the `Alt-svc connecting` line twice with `--http3`.
- **Seen to fail without the fix:** the six cases of `TcpConnectorQuicTests.ConnectToFailure.cs` that expect `via`, on Linux in a container with the old library. The four without a mapping that applies passed there.
- **A test failed once** in that same run and passes otherwise: `ConnectMultiplexedAsync_WhenBothAddressesAreSilent_EachTimesOutAndFailedToConnectIsWrittenOnce`, `expected: 2`, `actual: 1` for the count of `ERR_HANDSHAKE_TIMEOUT` lines. Filed as BL-7392.
- The Integration tests were not run; the change is to the text of a message only.
## Log

- 2026-12-24: Created.
- 2026-12-25: Backlog -> Doing. Criteria at claim: 89aa3070 36657516 c271975f.
- 2026-12-25: Doing -> Done. CI run 51779334146 passed
