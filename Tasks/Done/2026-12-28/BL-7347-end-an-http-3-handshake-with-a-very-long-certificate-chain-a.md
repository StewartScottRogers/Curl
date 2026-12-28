---
id: BL-7347
title: End an HTTP/3 handshake with a very long certificate chain as curl does
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Wire/Quic/Curl.Quic.UnitLibrary/QuicHandshakeFailures.cs, Wire/Quic/Curl.Quic.UnitLibrary/QuicClientConnectionState.cs, Wire/Quic/Curl.Quic.UnitLibrary/QuicClientSettings.cs, Security/Tls/Curl.Tls.UnitLibrary/HandshakeMessageLimits.cs, Security/Tls/Curl.Tls.UnitLibrary/Tls13ClientSettings.cs, Security/Tls/Curl.Tls.UnitLibrary/Tls13ClientHandshake.cs]
requirement: none
created: 2026-12-24
completed: 2026-12-27
---
# BL-7347 — End an HTTP/3 handshake with a very long certificate chain as curl does

## Goal

Over HTTP/3 a server whose certificate chain is longer than curl 8.24.0 takes ends as it does in curl.

## Context

Measured by session lane 3 on 2026-12-24 during BL-7327 with `-k --http3-only` against nginx on the same computer, whose chain repeats one certificate. curl 8.24.0 is the Linux image `i81b4u/byo-curl:8.24.0-2026121601` (OpenSSL 4.1.1) and
curl's own Windows build (LibreSSL); Curl was measured on Linux.

| Certificate message | curl, Linux | curl, Windows | Curl |
| --- | --- | --- | --- |
| 48,844 bytes | 0 | 0 | 0 |
| 65,124 bytes to 102,400 | 56, `Failure when receiving data from the peer` | the same | 0 |
| 102,401 bytes to about 105,000 | 60 | 56 | 0 before BL-7327, not measured since |
| more, to 256 KB | 60 | 56 | 7, naming `CryptoBufferExceeded` |
| more than 256 KB | 60 | 60 | 7, the same |

ngtcp2 holds about 64 KB of handshake bytes; the TLS library's own limits are 102,400 bytes in OpenSSL and 256 KB in LibreSSL (ADR-1898). Where between 48,844 and 65,124 bytes curl stops was not measured.

## Acceptance criteria

- [x] The longest chain curl 8.24.0 accepts over HTTP/3 is measured on Windows and Linux, and Curl accepts no longer one and ends with the same exit code and message.
- [x] A focused unit test in the changed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482) and is platform-neutral.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Measured on 2026-12-27, nginx 1.30.8 on the same computer with one self-signed certificate padded to an exact length, `-k
--http3-only`, curl 8.24.0 on Windows (official build, LibreSSL) and Linux (OpenSSL):

- Both take 65,536 bytes of the server's Handshake CRYPTO stream (EncryptedExtensions, Certificate, CertificateVerify,
  Finished) and end at one more with exit 56, `Failed to connect to H port P after N ms: Failure when receiving data from the
  peer`. With nginx's 133-byte EncryptedExtensions that is a 65,074-byte certificate with an RSA-2048 key (65,075 fails) and
  64,818 with RSA-4096.
- A Certificate body over the TLS library's limit is refused from its header first, exit 60: 102,400 bytes on Linux
  (certificate 102,391 gives 56, 102,392 gives 60), 262,144 on Windows (262,135 and 262,136).

Curl now does the same: `QuicClientConnectionState` ends the handshake past 65,536 bytes, and the Windows build's QUIC
settings read a Certificate of up to 262,144 bytes. The fix is in more files than the `touches` line names. Full gates: GitHub run 52199372758 passed.

End to end after the fix (published build, 127.0.0.1, DER 262135, 262136, 102391, 102392, 65074, 65075): on Windows Curl and curl 8.24.0 gave the same exit code and message for all six (56, 60, 56, 56, 200, 56); on Linux Curl gave 60, 60, 56, 60, 200, 56, as the limits above say.

## Log

- 2026-12-24: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 822b3863 47f88e4b c271975f.
- 2026-12-27: Doing -> Done. CI run 52211066811 passed
