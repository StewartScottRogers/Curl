# ADR-1795: `--cert-status` is checked over QUIC on every platform and finds the issuer in the verified chain

- **Status:** Accepted
- **Date:** 2026-12-23
- **Amended by:** ADR-1822 (`--http3` that falls back to TCP on Windows is checked there too), ADR-1868 (a response that cannot be decoded, or was not asked for)

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7137.

## Context

Over HTTP/3 Curl neither asked for a stapled OCSP response nor judged one, so `--cert-status` was
silently not checked. On Windows the option was also dropped before the QUIC connect saw it, because
curl's Schannel build ignores it over TCP (ADR-0795).

Measured with curl 8.24.0 on Windows (LibreSSL for QUIC) and on Linux (OpenSSL 4.1.1), against a QUIC
server that staples each response, with `--http3-only --cacert root.crt --cert-status`. Both answer alike:

| Staple | Exit | Reason lines under `-v` |
|---|---|---|
| none | 91 | `No OCSP response received` |
| good, signed by the issuer or its authorised responder | 0 | `SSL certificate status: good (0)` |
| good, the server sends its leaf alone | 0 | `SSL certificate status: good (0)` |
| revoked | 91 | `SSL certificate status: revoked (1)`, `SSL certificate revocation reason: ...` |
| unknown | 91 | `SSL certificate status: unknown (2)` |
| expired, from the future, or revoked and expired | 91 | `OCSP response has expired` |
| wrongly signed, by another key or an unauthorised responder | 91 | `OCSP response verification failed` |
| for another certificate | 91 | `Could not find certificate ID in OCSP response` |
| `tryLater` | 91 | `Invalid OCSP response status: trylater (3)` |

- The message is always `Failed to connect to <host>:<port> after N ms: SSL server certificate status
  verification FAILED`, and curl closes the connection with the transport error `INTERNAL_ERROR`.
- Under `-k` every one is exit 91, the good one too (ADR-0862).
- The status is judged before the pinned key: a wrong pin without a staple is 91, with a good staple 90.
- curl on Linux over TCP (`openssl s_server -status_file`) answers the same in each case tried, the leaf
  sent alone and the revoked and expired response among them. ADR-0944 had measured curl 8.18.0 on OpenSSL
  3.5.5 refusing a good staple when the leaf came alone.

## Decision

- `QuicDialer` asks for the staple and, once the handshake is over, judges it with
  `StapledCertificateStatus`; anything but good is exit 91. `TlsClientOptionsMapping.ForQuic` gives a QUIC
  connect the option on every platform. ADR-0795 still holds for TCP.
- `StapledCertificateStatus` looks for the issuer in the chain that verified, over TCP too. This replaces
  ADR-0944's outcome where the trust store holds the issuer. The response must still be signed by that
  issuer or a responder it authorised.
- `OcspStapleVerifier.Verify` judges whether a response is current before it reads its status. The order for
  Schannel's revocation check is not measured here and stays as it was.

## Consequences

- `--cert-status` over HTTP/3 fails where it used to pass unchecked.
- `--http3` that falls back to TCP on Windows is not checked there, as Schannel ignores the option.
- A response that cannot be decoded is exit 91 `Invalid OCSP response` on both builds. curl on Windows gives
  that; curl on Linux refuses it over QUIC during the handshake, exit 60. A separate task covers it.