# ADR-2000: what the memcached client does around its connection and its data

- **Status:** Accepted
- **Date:** 2026-12-27

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7450.

## Context

The memcached specification (version 1, shared with Surl) says several URLs for one server go over one connection, and
how much of a piped upload is held. It does not say what becomes of the connection after a failed command.

## Decision

- Connections are kept by curl's own connection pool, keyed by the scheme, host and port.
- A connection carries the next command only when the last reply was read to its end and said something the protocol
  defines for the command: success, a missing key (exit 78) or an item not stored (exit 25). After any other error
  (exit 8, 67 or 56), or bytes beyond the reply, it is closed, because what follows on it cannot be trusted.
- The whole upload, from a file or a pipe, is read before connecting, at most 67,108,864 bytes; more is exit 55.
  `-d`'s data is already held and is not limited.
- A reply is held whole and written only once complete, so a failure writes nothing.
- `--ssl-reqd` with `memcached://` is exit 64, as for the other extensions without in-band TLS.

## Login and TLS (BL-7451)

- An answer to `version` other than `VERSION` or `CLIENT_ERROR unauthenticated` ends the transfer (exit 8) with the
  password unsent: the specification says only when the password is sent.
- A refused login is exit 67 with a fixed message; the server's text, which could repeat the password, is not shown.
- A connection is pooled under the scheme and the user name, because a login belongs to its connection. It is asked about
  once, when it is new.
- A URL without credentials gives no login: `CLIENT_ERROR unauthenticated` is exit 67 (case L3).
