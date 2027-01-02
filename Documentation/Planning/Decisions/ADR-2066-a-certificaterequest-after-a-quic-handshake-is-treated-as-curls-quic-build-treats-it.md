# ADR-2066: A CertificateRequest after a QUIC handshake is treated as curl's QUIC build treats it

- Status: Accepted
- Date: 2027-01-02
- Decided by Claude under Stewart's delegation
- Task: BL-7726

## Context

RFC 9001 section 4.4 forbids a server to authenticate a client after a QUIC handshake, and BL-7726 was filed to close such
a connection with PROTOCOL_VIOLATION. Measured on 2027-01-02, with a loopback server that sent a CertificateRequest in a
1-RTT CRYPTO frame:

- curl 8.24.0 from curl.se for Windows (LibreSSL 4.4.1): no answer and no close. The transfer went on.
- curl 8.24.0 built on Alpine with OpenSSL 3.5.10 and ngtcp2 1.16.0, as the Linux build: answered with 48 bytes of CRYPTO
  (an empty Certificate and Finished) without `--cert`, and 510 bytes (Certificate, CertificateVerify, Finished) with it.
  The transfer went on.

Curl answered as the second with the OpenSSL settings already. With the LibreSSL settings, which offer no
`post_handshake_auth`, it closed the connection with crypto error 0x10a (`unexpected_message`).

## Decision

Curl matches the measured curl of each platform and does not send PROTOCOL_VIOLATION. The LibreSSL QUIC settings set
`Tls13ClientSettings.PassesOverUninvitedCertificateRequest`: such a request is neither read nor answered. The OpenSSL
settings are unchanged. `QuicDialer` disposes the `--cert` certificate once connected, but the signing key taken from it
is a separate object, so the later answer can still sign.

## Consequences

A server that breaks RFC 9001 section 4.4 is tolerated, as curl tolerates it. The LibreSSL build also ignored a stray
Finished and a malformed NewSessionTicket after the handshake; Curl still refuses those.
