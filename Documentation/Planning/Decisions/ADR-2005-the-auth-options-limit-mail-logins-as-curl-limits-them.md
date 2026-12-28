# ADR-2005 — The auth options limit mail logins as curl limits them

- **Status:** Accepted
- **Date:** 2026-12-27
- **Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions").

## Context

The outside fitness review of 2026-12-27 found that `--digest`, `--ntlm` and `--negotiate` did not stop Curl sending
the password with `AUTH PLAIN` to a POP3, SMTP or IMAP server (STD-628). curl 8.24.0 was measured with a loopback
server over every pair of `--basic`, `--digest`, `--ntlm`, `--negotiate` and `--anyauth`, with `--oauth2-bearer` and
`--login-options`, on the three protocols (BL-7465 Notes).

## Decision

Curl does what curl does, on every platform:

- The auth schemes give the SASL mechanisms: Basic is PLAIN and LOGIN, `--digest` DIGEST-MD5, `--ntlm` NTLM,
  `--negotiate` GSSAPI, a bearer token OAUTHBEARER and XOAUTH2. Basic alone, or schemes naming none of these, give
  every mechanism but EXTERNAL.
- Under anything but Basic alone there is no `USER`/`PASS`, `APOP` or `LOGIN`; `--anyauth` too.
- `--login-options AUTH=<mechanism>` replaces the set, and `AUTH=*` restores the default, logins without SASL included.

The rule lives in `SaslMechanismPreference`, which the three mail handlers build from the transfer's auth schemes. LDAP
already mapped the schemes to mechanisms and is unchanged.

Curl has no SASL NTLM mechanism, so under `--ntlm` it sends nothing and exits 67. curl 8.24.0's official Windows build
and the Linux reference have no NTLM either; Git for Windows' curl 8.21.0 sends `AUTH NTLM` where a server offers it.

## Consequences

A command that asked for a non-cleartext method and relied on the old fallback to PLAIN now exits 67, as with curl.
