# ADR-1990: Curl judges a ServerKeyExchange's group first and echoes a CertificateRequest's context, as OpenSSL does

- **Status:** Accepted
- **Date:** 2026-12-26

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7415. It closes what ADR-1967 left open.

## Context

Measured on 2026-12-26 with `curlimages/curl:8.24.0` (OpenSSL 3.5.10) and, on Windows 11, curl 8.24.0's Schannel build:

| Message | OpenSSL build | Schannel build |
|---|---|---|
| TLS 1.2 ServerKeyExchange, cut short, of a group not offered | exit 35, `0A00017A` `wrong curve` | exit 35, `SEC_E_INVALID_TOKEN` |
| TLS 1.3 CertificateRequest with a context, during the handshake | exit 0; the client's Certificate echoes the context | exit 35, `SEC_E_INVALID_TOKEN` |
| TLS 1.3 CertificateRequest without a context, once connected | exit 0; the client's Certificate has none | exit 0 |

RFC 8446 section 4.3.2 leaves the context empty during the handshake and asks for a unique one after it. Curl refused both of the last two rows with
`illegal_parameter`, and looked for the whole ServerKeyExchange before its group.

## Decision

- `Tls12ServerKeyExchange.Decode` takes the groups the client offered and refuses any other as soon as it has read the group, ahead of the
  public value and the signature.
- `Tls13ClientSettings.AcceptsCertificateRequestContextInHandshake` lets a CertificateRequest during the handshake carry a context, which the
  client's Certificate echoes. The OpenSSL build sets it over TCP. Without it the request is refused, as Schannel does.
- Once connected, a CertificateRequest without a context is answered on both builds.

## Consequences

- A group that was not offered is refused even when the message's signature is wrong too.
- QUIC keeps refusing a context during the handshake: that was not measured.
