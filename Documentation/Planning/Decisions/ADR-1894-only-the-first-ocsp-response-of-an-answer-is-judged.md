# ADR-1894: only the first OCSP response of an answer is judged, whatever follows it

- **Status:** Accepted
- **Date:** 2026-12-24
- **Amends:** ADR-1868

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7284.

## Context

Curl refused an OCSP response with bytes after it as malformed. Measured on 2026-12-24 against a test server on the same computer, with
`--cert-status`: curl 8.24.0 on Linux over TCP (OpenSSL 3.5.10 and 4.1.1) and over HTTP/3 (OpenSSL 4.1.1), and on Windows over both
(LibreSSL). The last two columns are the revocation check of the Schannel build of curl 8.23.0, the one Windows carries.

| Response | `--cert-status`, all of them | Schannel, stapled | Schannel, fetched |
|---|---|---|---|
| good, then `00 00` or a revoked response | good | good | good |
| good, then text or one byte `FF` | good | good | not measured |
| revoked, then `00 00` or a good response | 91, revoked | 60, revoked | 60, revoked |
| `00 00` after the `BasicOCSPResponse`, in its octet string | good | good | good |
| unknown, expired, with a bad signature or for another certificate, then `00 00` | 91, as without them | 60, status unknown | not measured |
| for another certificate or `tryLater`, then a good response | 91, as without it | 60, status unknown | not measured |
| an extra field inside the `BasicOCSPResponse` | 91, `Invalid OCSP response` | 60, status unknown | 60, status unknown |
| an extra field inside the `OCSPResponse` | 91; OpenSSL 4.1.1 ends the handshake (35, 60 over HTTP/3) | 60, status unknown | not measured |

## Decision

- `OcspBasicResponse.Read` reads the first `OCSPResponse`, and the first `BasicOCSPResponse` in it, and leaves what follows either unread. It
  does so for `--cert-status` and for the Schannel build's revocation check.
- An extra field inside either is still malformed.

## Consequences

- Nothing that failed the check for another reason passes now: the signature, the certificate, the status and the times are judged on the
  first response alone. A later response neither helps nor harms it.
- A revoked response with bytes after it is now reported as revoked. The Schannel build's check took it for no answer before.
- curl also reads responses written in BER, which Curl still refuses (BL-7317).
