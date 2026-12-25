# ADR-1868: over QUIC a staple that was not asked for, or cannot be decoded, ends as each TLS library ends it

- **Status:** Accepted
- **Date:** 2026-12-23
- **Amends:** ADR-1795
- **Amended by:** ADR-1894 (bytes after a response), ADR-1895 (the staples over TCP, and every other TLS failure over QUIC)

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7144.

## Context

Measured on 2026-12-23 with curl 8.24.0 and `--http3-only --cacert root.crt`, on Windows (LibreSSL) and Linux (OpenSSL 4.1.1), against a QUIC
server on the same computer that staples each response. "Accepted" means the connection opened and the certificate was verified.

| Staple | Windows | Windows `--cert-status` | Linux | Linux `--cert-status` |
|---|---|---|---|---|
| good | accepted | accepted | 60 | accepted |
| good, two more bytes after it | accepted | accepted | 60 | accepted |
| no `OCSPResponse`, or one cut off | accepted | 91 | 60 | 60 |
| `OCSPResponse` without a `BasicOCSPResponse`, or of another type | accepted | 91 | 60 | 91 |
| `tryLater`, revoked | accepted | 91 | 60 | 91 |

- Each 60 in the table is `Failed to connect to <host>:<port> after N ms: SSL peer certificate or SSH remote key was not OK`, with `-k` too. `-v`
  gives no reason and no handshake lines, `%{ssl_verify_result}` is 1 and `%{num_certs}` 0.
- The 91s for a response that says nothing are `Invalid OCSP response`, as before.

## Decision

- The Windows build passes over a staple it did not ask for (`Tls13ClientSettings.IgnoresUnrequestedOcspResponse`). It is no check left out:
  curl makes none without `--cert-status`.
- The OpenSSL build refuses one, and with `--cert-status` refuses bytes that do not begin with an `OCSPResponse`
  (`Tls13ClientSettings.RefusesUndecodableOcspResponse`). Either is exit 60 over QUIC.
- Only `QuicDialer` sets both. TCP was not measured and stays as it was.

## Consequences

- A good response with bytes after it was still exit 91 in Curl. Since ADR-1894 it passes, as in curl.
- Any other extension a server sends unasked was left at exit 35 over QUIC; ADR-1895 measures it.
