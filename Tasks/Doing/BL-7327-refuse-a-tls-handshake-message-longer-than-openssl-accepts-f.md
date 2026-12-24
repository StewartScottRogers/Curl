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
completed:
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

- [ ] The limit of each handshake message type a client reads is measured with curl 8.24.0 over TLS 1.2 and TLS 1.3, and Curl refuses a longer one with the same exit code and message.
- [ ] A message over the limit is refused from its header, before its body is read.
- [ ] A certificate with bytes after its DER is refused as curl refuses it.
- [ ] A focused unit test in the changed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482) and is platform-neutral.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: f591d34a 378b6150 6fb22ea4 47f88e4b c271975f.
