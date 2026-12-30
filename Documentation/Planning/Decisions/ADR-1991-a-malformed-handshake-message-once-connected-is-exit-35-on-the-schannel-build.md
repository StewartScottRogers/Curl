# ADR-1991: A malformed handshake message once connected is exit 35 on the Schannel build

- **Status:** Accepted
- **Date:** 2026-12-26

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7414. It closes what ADR-1967 left open on Windows.

## Context

curl's Schannel build hands a handshake message that arrives once connected, such as a TLS 1.3 session ticket, back to
`InitializeSecurityContext`. Measured on 2026-12-26 on Windows 11 with curl 8.24.0's Schannel build (8.23.0 gives the same), against a server on
the same computer that sent one malformed message before the response, inside its head or inside its body:

| Message | curl |
|---|---|
| NewSessionTicket of zeros, or CertificateRequest of zeros or cut short | exit 35, `schannel: next InitializeSecurityContext failed: SEC_E_INVALID_TOKEN (0x80090308) - ...` |
| empty CertificateRequest, during the handshake as well | exit 35, `schannel: next InitializeSecurityContext failed: SEC_E_INVALID_PARAMETER (0x8009035d) - ...` |

`https`, `imaps`, `pop3s`, `smtps`, `ftps`, `gophers`, `wss` and `mqtts` all gave exit 35 with that text. `ldaps` gave exit 38 on both.

`SslStream` tells such a failure from a record that does not decrypt: it wraps the handshake's `AuthenticationException` in the read's `IOException`.
For `SEC_E_INVALID_PARAMETER`, which it has no name for, it wraps a `System.Net.InternalException` whose message ends with the status.

## Decision

- `SslStreamConnection` words such a read with the handshake's own text, on the Schannel build.
- `MissingCloseNotifyException`, the exception whose text a protocol prints for a read TLS ended, carries the exit code. It is 56 unless named.
- HTTP reports that code. The other protocols get it from the engine: ADR-1993 (BL-7432).

## Consequences

- Inside an HTTPS proxy's TLS tunnel such a read stays exit 56. Since BL-7607 (ADR-1558) its text names the status, no longer the aborted receive of BL-5388. It was not measured.
- The status in an `InternalException` is read from its message, as Curl already did for `CRYPT_E_REVOKED` (STD-444). If .NET rewords that
  message, the text falls back to the one Curl gave before.
