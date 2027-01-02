---
id: BL-7726
title: QUIC refuses a CertificateRequest after the handshake, as RFC 9001 section 4.4 requires
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Wire/Quic, Security/Tls]
requirement: none
created: 2027-01-01
completed: 2027-01-02
---
# BL-7726 — QUIC refuses a CertificateRequest after the handshake, as RFC 9001 section 4.4 requires

## Goal

A TLS CertificateRequest received over QUIC after the handshake closes the connection with PROTOCOL_VIOLATION (RFC 9001 section 4.4).

## Context

Found while fixing BL-7721. `QuicClientSettings.CreateOpenSslTlsSettings` offers `post_handshake_auth`, as OpenSSL does, so `Tls13ClientHandshake` answers such a request; `QuicClientConnectionState.ReceiveCrypto` passes it on unchecked. `QuicDialer` has disposed the `--cert` key by then, so signing may throw. Read from the code, not measured: measure what curl 8.24.0 does with `--http3` first and match it.

## Acceptance criteria

- [x] The Notes say what curl 8.24.0 does when a server asks for a certificate after a QUIC handshake.
- [x] A focused unit test in `Curl.Quic.UnitTests` pins the same outcome, with a client certificate whose key is disposed.

## Notes

- Commit bcf65b08c3.

- Measured curl 8.24.0, ADR-2066: the Windows build (LibreSSL) neither answers nor closes; an OpenSSL build (Alpine container) answers with an empty Certificate, or with the `--cert` certificate and CertificateVerify, and goes on. Neither closes with PROTOCOL_VIOLATION, so the Goal and title are not what was done: Curl matches curl.
- The premise that signing may throw does not hold: `QuicDialer` disposes the certificate, not the key taken from it. Curl with the LibreSSL settings closed with 0x10a; it now passes the request over.
- Tests: Quic 584 passed, TLS 1833 passed.

## Log

- 2027-01-01: Created.
- 2027-01-02: Backlog -> Doing. Criteria at claim: dd600cfa 7a9e6d71.
- 2027-01-02: Doing -> Done. CI run 53285970645 passed
