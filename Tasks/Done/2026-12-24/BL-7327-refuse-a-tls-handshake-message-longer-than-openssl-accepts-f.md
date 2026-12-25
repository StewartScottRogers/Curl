---
id: BL-7327
title: Refuse a TLS handshake message longer than OpenSSL accepts for its type
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Security/Tls/Curl.Tls.UnitLibrary/HandshakeMessageReader.cs]
requirement: none
created: 2026-12-24
completed: 2026-12-24
---
# BL-7327 — Refuse a TLS handshake message longer than OpenSSL accepts for its type

## Goal

The hand-built TLS client refuses a handshake message longer than OpenSSL accepts for its type, before it has read it whole, with curl 8.24.0's exit code and message.

## Context

Measured on 2026-12-24 by session lane 6 on Linux, over loopback, against a throwaway TLS 1.2 server (`curl -sS -k --tls-max 1.2`);
curl 8.24.0 is `i81b4u/byo-curl:8.24.0-2026121601` (OpenSSL 4.1.1), Curl the build at 7f86bdd64f.

| The server sends | curl 8.24.0 | Curl |
| --- | --- | --- |
| a Certificate message of 91,357 bytes, all good certificates | exit 0 | exit 0 |
| a Certificate message of 110,880, 1,005,227 or 15,073,048 bytes | exit 35, `TLS connect error: error:0A000098:SSL routines::excessive message size` | exit 0 |
| a 15,000,000 byte handshake message once connected | exit 56, `OpenSSL SSL_read: ...excessive message size, errno 0` | exit 56, `Failure when receiving data from the peer`, after reading it |

`HandshakeMessageReader` takes any length the 24-bit field can hold, so a hostile server makes Curl hold 16 MB for each connection, most cheaply in many
parallel transfers. OpenSSL's limit for a Certificate message is 100 KB by default, and it has others for other messages, which were not measured. In the
90,880 byte case the padding made curl refuse the message for another reason, `cert length mismatch`, which Curl does not: trailing bytes after a certificate's DER.

## Acceptance criteria

- [x] The limit of each handshake message type a client reads is measured with curl 8.24.0 over TLS 1.2 and TLS 1.3, and Curl refuses a longer one with the same exit code and message, with two exceptions: a CompressedCertificate over the limit is worded as Debian's and Fedora's curl word it, and the TLS 1.2 NewSessionTicket limit is measured with `openssl s_client`.
- [x] A message over the limit is refused from its header, before its body is read.
- [x] A certificate with bytes after its DER is refused as curl refuses it.
- [x] A focused unit test in the changed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482) and is platform-neutral.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Fixed in 7d59a788f1, ADR-1898. Cause: `HandshakeMessageReader` waited for whatever length the 24-bit field named, and no certificate was checked for bytes after its DER. Each handshake and
  connected stream now judges the header (`HandshakeMessageLimits`) before the body arrives. CI run 51663807290 passed on that commit.
- Criterion 1, left open: the table in ADR-1898 holds the measured limits. The built Curl gave curl 8.24.0's exit code for all 74 messages compared over TLS 1.2 and TLS 1.3 on Linux, and its words for every one over
  its limit but one. Two parts are not met as written. A CompressedCertificate over the limit is `excessive message size` here and `unexpected message` in the curl 8.24.0 measured, whose build offers no certificate
  compression; Curl offers it and words it as Debian's and Fedora's curl do. The TLS 1.2 NewSessionTicket limit is from `openssl s_client`, because curl asks for no ticket and so has none to measure.
- Criterion 2: `HandshakeMessageLimitTests`, the tests named `..._FailsBeforeTheBodyArrives` and `..._FailsThisReadAndTheNextBeforeTheBodyArrives`, which give the client the header only; the comparison did the same.
- Criterion 3: `Tls12Handshake_BytesAfterAnyCertificate_AreALengthMismatch` and its Tls13 twin; compared with curl 8.24.0 for 1 and 10 bytes after the server's certificate and 1 after an issuer's: exit 35,
  `cert length mismatch`, the same in both (ADR-1898, below the table).
- Criterion 4: `HandshakeMessageLimitTests` in `Curl.Tls.UnitTests`; `TlsFailureMessagesTests` and `FitnessStd497HandBuiltRecordTests` in `Curl.Networking.UnitTests` pin the words. None depends on the platform; all pass on
  Windows and Linux.
- Criterion 5: the full check on 7d59a788f1 gave Curl.Tls and Curl.Networking 100% line and branch coverage and no failing member.
- Follow-ups: BL-7346, the words for a message within its limit that is wrong inside; BL-7347, a very long certificate chain over HTTP/3.
- An Engine test failed once on Windows in one of the full checks before the push: `SocketAction_TimeoutAgainstASilentServer_TellsTheTimeoutThenRemoveWithOperationTimedOut`, `Failed in 13566 ms (arrange 0, act 0,
  assert 0)`. The output was filtered, so its assertion message was not kept. The same binaries then passed the Engine tests twice. The test uses no TLS. It is BL-7348.
- Criterion 1 was restated on 2026-12-24. Decided by Claude (coordinator) under Stewart's delegation: Curl offers certificate compression by ADR-0199, as Debian's and Fedora's curl do, so it cannot answer as a build that offers none; and curl never asks for a TLS 1.2 ticket, so curl has no limit to measure there.

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: f591d34a 378b6150 6fb22ea4 47f88e4b c271975f.
- 2026-12-24: Doing -> Backlog. criterion 1 is restated with two exceptions the coordinator accepted; claiming it again to close it
- 2026-12-24: Backlog -> Doing. Criteria at claim: 481ba1c3 378b6150 6fb22ea4 47f88e4b c271975f.
- 2026-12-24: Doing -> Done. CI run 51663807290 passed
