---
id: BL-7726
title: QUIC refuses a CertificateRequest after the handshake, as RFC 9001 section 4.4 requires
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Wire/Quic/Curl.Quic.UnitLibrary/QuicClientConnectionState.cs]
requirement: none
created: 2027-01-01
completed:
---
# BL-7726 — QUIC refuses a CertificateRequest after the handshake, as RFC 9001 section 4.4 requires

## Goal

A TLS CertificateRequest received over QUIC after the handshake closes the connection with PROTOCOL_VIOLATION (RFC 9001 section 4.4).

## Context

Found while fixing BL-7721. `QuicClientSettings.CreateOpenSslTlsSettings` offers `post_handshake_auth`, as OpenSSL does, so `Tls13ClientHandshake` answers such a request; `QuicClientConnectionState.ReceiveCrypto` passes it on unchecked. `QuicDialer` has disposed the `--cert` key by then, so signing may throw. Read from the code, not measured: measure what curl 8.24.0 does with `--http3` first and match it.

## Acceptance criteria

- [ ] The Notes say what curl 8.24.0 does when a server asks for a certificate after a QUIC handshake.
- [ ] A focused unit test in `Curl.Quic.UnitTests` pins the same outcome, with a client certificate whose key is disposed.

## Notes

## Log

- 2027-01-01: Created.
