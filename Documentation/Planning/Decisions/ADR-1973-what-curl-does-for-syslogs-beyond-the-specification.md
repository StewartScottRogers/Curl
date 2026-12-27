# ADR-1973: what curl does for syslogs:// beyond the specification

- **Status:** Accepted
- **Date:** 2026-12-26

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7398.

## Context

The syslog specification shared with Surl and RFC 5425 leave open what ALPN is offered and what
`--syslog-transport` does with a `syslogs:` URL beyond not changing it.

## Decision

- No application protocol is offered in the handshake: RFC 5425 names none.
- `--syslog-transport` does not change `syslogs:`, but a value that names no transport is still exit 2, so a typing
  mistake is reported whatever the scheme.
- TLS and proxy options act as for every other TLS transfer of this build; on Windows a client certificate is therefore
  read as Schannel curl reads it (PKCS#12, not PEM). A proxy is reached as for `--syslog-transport tcp`, so a SOCKS4
  proxy carries `syslogs:`.
