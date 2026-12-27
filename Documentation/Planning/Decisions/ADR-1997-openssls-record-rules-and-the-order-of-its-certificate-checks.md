# ADR-1997: OpenSSL's rules for alerts and empty records in a handshake, and the order of its certificate checks

- Status: Accepted
- Date: 2026-12-27
- Tasks: BL-7040 (STD-497, STD-551)
- Decided by Claude under Stewart's delegation.
- Amends ADR-1269 (the order of the checks after trust).

## Context

Measured with curl 8.24.0 on OpenSSL 3.5.10 (`curlimages/curl:8.24.0`) and `i81b4u/byo-curl:8.24.0-2026121601`, against
loopback servers. The hand-built client, which `-v` takes on Linux, ended a handshake at the first warning alert or empty
record; OpenSSL passes over a few. And OpenSSL refuses a chain for the first fault its checks meet, in their order, where Curl
took trust, extensions, name constraints, signature, dates and then the revocation lists. A `--cacert` intermediate that was out
of date was accepted, where curl refuses it.

## Decision

- `OpenSslHandshakeRecordRules` in `Curl.Tls` holds the rules, applied only when `AppliesOpenSslRecordRules` is set, which
  `HandBuiltTlsProvider` does for the OpenSSL build over TCP. Up to 4 warnings and 32 empty handshake or change_cipher_spec
  records in a row are passed over; the next is refused. An alert that is not two bytes, a level that does not exist and a
  `no_renegotiation` warning are refused, each with OpenSSL's reason (`TlsReadFault`). Once TLS 1.3 is negotiated the only
  warning passed over is `user_canceled`.
- A server that closes during the handshake is answered with `decode_error`, wherever it closes.
- `ServerCertificateVerification` refuses in OpenSSL's order: building the chain, purpose, extensions, revocation lists, then
  signature, dates and name constraints, and the host name last.
- The dates of a listed intermediate that is the trust anchor count. With `--crlfile` such an intermediate is no trust anchor,
  as OpenSSL then looks for its issuer: verify result 2.
- An origin refused behind an HTTPS proxy keeps exit 60: curl's exit 35 with an empty error is a defect, listed in
  `Documentation/Known-Upstream-Curl-Defects.md`.

## Consequences

The Schannel build and QUIC keep their behaviour: the first alert ends the handshake.
