# ADR-1918: A resumed TLS handshake reports what the full one behind its session found

- **Status:** Accepted
- **Date:** 2026-12-24
- **Amends:** ADR-0319, ADR-1877

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7303, BL-7319 and BL-7292.

## Context

A resumed handshake shows no certificate and, below TLS 1.3, exchanges no key, so Curl's OpenSSL build reported neither. OpenSSL answers for both from
the session. Measured on 2026-12-24 on Linux with curl 8.24.0 (OpenSSL 4.1.1), over TLS 1.2 and 1.3, for an origin and an HTTPS proxy:

- `%{ssl_verify_result}` and `%{proxy_ssl_verify_result}` of a resumed connection are those of the first: 20 again under `-k`, 0 again when verified.
- `-v` writes `SSL verify result:` in hexadecimal after `SSL reusing session`, and the server's certificate, verify result and pin's hash after the
  handshake, without the chain's `Certificate level` lines.
- When the server does not resume the session, `-v` says `SSL session not resumed by server, doing full checks`.

## Decision

- The session carries the verify result, the server's certificate and, below TLS 1.3, the key exchange group of the full handshake behind it, and a resumed
  handshake reports them. A session file keeps the verify result in OpenSSL's own field, `verify_result [5]`.
- Without `-k`, a session whose verify result is not 0 is not offered, so the server's certificate is checked again in a full handshake.
  By its source curl would offer it and then refuse the connection. This was not measured: the reference build has no `--ssl-sessions`.

## Consequences

- No connection is accepted that was refused before: what is reported changes, and one kind of session is no longer offered.
- Curl itself never keeps such a session where a run without `-k` finds it, so only an edited session file can hold one.
- The Schannel build reports none of this, as before.
