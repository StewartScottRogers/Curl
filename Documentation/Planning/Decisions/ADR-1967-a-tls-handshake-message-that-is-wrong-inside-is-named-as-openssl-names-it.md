# ADR-1967: a TLS handshake message that is wrong inside is named as OpenSSL names it

- **Status:** Accepted
- **Date:** 2026-12-26

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7346. It follows ADR-1898, which left this open.

## Context

The hand-built TLS client knew only the alert a malformed message calls for, and worded the failure by it. OpenSSL queues a reason of its own.
Measured on 2026-12-26 with curl 8.24.0 (`i81b4u/byo-curl:8.24.0-2026121601`, OpenSSL 4.1.1), `-k`, against a server in the same container
network that replaces one message:

| Message | What is wrong | Reason | Alert sent |
|---|---|---|---|
| ServerHello | the extensions do not fill the rest of it | `0A00010F` `bad length` | `decode_error` |
| ServerHello | cut short before them | `0A00009F` `length mismatch` | `decode_error` |
| CertificateStatus | empty, or a type other than 1 | `0A000149` `unsupported status type` | `decode_error` |
| ServerKeyExchange | a curve type other than 3, or a group not offered | `0A00017A` `wrong curve` | `illegal_parameter` |
| CertificateRequest, TLS 1.2 | an empty or odd list of signature schemes | `0A000168` `signature algorithms error` | `internal_error` |
| CertificateRequest, TLS 1.3 | no `signature_algorithms`, whatever follows the extensions | `0A000070` `missing sigalgs extension` | `missing_extension` |
| CertificateRequest, TLS 1.3 | the extensions run past its end | `0A00010F` `bad length` | `decode_error` |
| CertificateVerify, TLS 1.3 | a scheme not offered, whatever follows it | `0A000172` `wrong signature type` | `illegal_parameter` |
| Finished | another length | `0A00006F` `bad digest length` | `decode_error` |
| Finished | the right length, the wrong hash | `0A000095` `digest check failed` | `decrypt_error` |
| NewSessionTicket, TLS 1.3 | fields that do not add up | `0A00009F` `length mismatch` | `decode_error` |

During the handshake that is exit 35, `TLS connect error: error:<reason>`; once connected it is exit 56, `OpenSSL SSL_read: ... error:<reason>, errno 0`.

## Decision

- `TlsMessageFault` names what was wrong. The decoder or handshake that finds it reports it beside the alert, on `TlsDecodeResult`,
  `TlsHandshakeFailure` and `TlsAlertException`; `TlsFailureMessages` holds OpenSSL's words for each.
- The client looks in OpenSSL's order where the order decides the reason, and sends the alert OpenSSL sends. So a TLS 1.2 CertificateRequest
  that lists no signature scheme now ends the handshake; it was accepted before.

## Consequences

- Schannel's words are chosen by the alert as before, and were not measured for these messages.
- Other reasons measured the same day are not matched: `bad extension` for an extension cut short, `length too short` for a one-byte
  ServerKeyExchange and `bad packet` for a one-byte CertificateVerify.
