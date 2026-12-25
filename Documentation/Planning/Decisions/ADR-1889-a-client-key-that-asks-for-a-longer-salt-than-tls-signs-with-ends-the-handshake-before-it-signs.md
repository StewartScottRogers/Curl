# ADR-1889: a client key that asks for a longer salt than TLS signs with ends the handshake before it signs

- **Status:** Accepted
- **Date:** 2026-12-24
- **Amends:** ADR-1865

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7258.

## Context

The parameters of an `id-RSASSA-PSS` key may name the shortest salt it signs with (RFC 4055 section 3.3). TLS's salt is always as long as the
hash (RFC 8446 section 4.2.3). ADR-1865 left that minimum unenforced: Curl signed, and the server refused the signature.

Measured on 2026-12-24 with curl 8.24.0 against `openssl s_server -Verify 3`, on OpenSSL 3.5.10 for each key and on 4.1.1 for the 33-byte SHA-256 key, TLS 1.2 and 1.3 alike:

| Hash | Least salt | curl |
| --- | --- | --- |
| SHA-256 | 0, 20, 32 | exit 0 |
| SHA-256 | 33, 64 | exit 35 |
| SHA-384 | 48 / 49 | exit 0 / 35 |
| SHA-512 | 64 / 65 | exit 0 / 35 |

The text of each failure is `TLS connect error: error:1C8000AC:Provider routines::pss saltlen too small`. `-v` shows that the Certificate, and in
TLS 1.2 the ClientKeyExchange, went out before an `internal_error` alert. Over HTTP/3 (OpenSSL 4.1.1 build) it is exit 60 with no reason, as other failures of the
client's own flight are.

## Decision

- `RsaTlsSigningKey` takes a `RsaPssKeyRestriction`, which holds the parameters' hash and least salt length. The salt does not change which
  scheme is chosen.
- Both handshakes ask `TlsSigningKey.RequiresLongerSaltThan` after they send the Certificate, and end with `internal_error` and
  `TlsHandshakeFailure.ClientKeyRequiresLongerSalt` in place of a CertificateVerify.
- `Tls12ClientConnection` sends the messages a failing handshake made before it sends the alert, as `Tls13ClientConnection` already did.

## Consequences

- The key never makes a signature its own parameters forbid.
- curl's Windows build, whose HTTP/3 uses LibreSSL, was not measured; Curl gives the same answer there.
