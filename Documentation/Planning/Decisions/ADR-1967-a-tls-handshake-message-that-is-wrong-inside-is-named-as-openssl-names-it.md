# ADR-1967: a TLS handshake message that is wrong inside is named as OpenSSL names it

- **Status:** Accepted
- **Date:** 2026-12-26

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7346. It follows ADR-1898, which left this open.

## Context

The hand-built TLS client knew only the alert a malformed message calls for, and worded the failure by it. OpenSSL queues a reason of its own.
Measured on 2026-12-26 with two builds of curl 8.24.0, `curlimages/curl:8.24.0` (OpenSSL 3.5.10) and `i81b4u/byo-curl:8.24.0-2026121601`
(OpenSSL 4.1.1), `-k`, against a server in the same container network that replaces one message. Both builds gave the same words and alerts:

| Message | What is wrong | Reason | Alert sent |
|---|---|---|---|
| ServerHello | the extensions do not fill the rest of it | `0A00010F` `bad length` | `decode_error` |
| ServerHello | cut short before them | `0A00009F` `length mismatch` | `decode_error` |
| ServerHello | no extensions, so no `renegotiation_info` | `0A000152` `unsafe legacy renegotiation disabled` | `handshake_failure` |
| ServerHello | an extension runs past the end of them all | `0A00006E` `bad extension` | `decode_error` |
| CertificateStatus, or a TLS 1.3 staple | empty, or a type other than 1 | `0A000149` `unsupported status type` | `decode_error` |
| ServerKeyExchange | a curve type other than 3, or a group not offered | `0A00017A` `wrong curve` | `illegal_parameter` |
| ServerKeyExchange | one byte | `0A0000A0` `length too short` | `decode_error` |
| CertificateRequest, TLS 1.2 | an empty or odd list of signature schemes | `0A000168` `signature algorithms error` | `internal_error` |
| CertificateRequest, TLS 1.3 | no `signature_algorithms`, whatever follows the extensions | `0A000070` `missing sigalgs extension` | `missing_extension` |
| CertificateRequest, TLS 1.3 | the extensions run past its end | `0A00010F` `bad length` | `decode_error` |
| CertificateVerify, TLS 1.3 | a scheme not offered, or for another kind of key, whatever follows it | `0A000172` `wrong signature type` | `illegal_parameter` |
| CertificateVerify, TLS 1.3 | one byte | `0A0000F0` `bad packet` | `decode_error` |
| Finished | another length | `0A00006F` `bad digest length` | `decode_error` |
| Finished | the right length, the wrong hash | `0A000095` `digest check failed` | `decrypt_error` |
| NewSessionTicket, TLS 1.3 | fields that do not add up | `0A00009F` `length mismatch` | `decode_error` |

During the handshake that is exit 35, `TLS connect error: error:<reason>`; once connected it is exit 56, `OpenSSL SSL_read: ... error:<reason>, errno 0`.

The Schannel build (curl 8.23.0 on Windows 11, the same server) ends each of these handshakes with exit 35 too, except for a TLS 1.3 staple
of another type, which it passes over. It refuses an empty list of signature schemes with `SEC_E_ILLEGAL_MESSAGE`.

## Decision

- `TlsReadFault` names what was wrong (ADR-1982 added records to it). The decoder or handshake that finds it reports it beside the alert, on `TlsDecodeResult`,
  `TlsHandshakeFailure` and `TlsAlertException`; `TlsFailureMessages` holds OpenSSL's words for each.
- The client looks in OpenSSL's order where the order decides the reason, and sends the alert OpenSSL sends. So a TLS 1.2 CertificateRequest
  that lists no signature scheme now ends the handshake wherever this client runs; it was accepted before.
- A TLS 1.3 staple of another status type is still `illegal_parameter` where the settings are not the OpenSSL build's: LibreSSL, which curl
  uses for QUIC on Windows, sends that (measured before, pinned in `StapledResponseRefusalTests`).

## Consequences

- On Windows Curl leaves these messages to Schannel through `SslStream`, so it already ends the handshake with curl's text, except for an empty
  TLS 1.3 CertificateRequest. Once connected, a malformed message is exit 35 to curl and exit 56 to Curl. ADR-1991 changed both (BL-7414).
- Two messages keep words of their own. A ServerKeyExchange that is both cut short and of a group not offered is `length mismatch`, where
  OpenSSL looks at the group first. A CertificateRequest with a context during a TLS 1.3 handshake is refused, where OpenSSL reads on. ADR-1990 changed both (BL-7415).
