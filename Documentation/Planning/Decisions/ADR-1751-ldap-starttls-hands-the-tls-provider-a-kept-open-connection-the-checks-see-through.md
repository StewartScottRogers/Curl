# ADR-1751 — `ldap` StartTLS hands the TLS provider a kept-open connection the certificate checks see through

- **Status:** Accepted
- **Date:** 2026-12-22

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-7097. Amends ADR-1141.

## Context

ADR-1141 keys a connection's port by the object the checking connector returned. `ldap` StartTLS gives the TLS
provider a wrapper around that connection, so a failed handshake can still unbind in plaintext. The lookup missed,
and `--dane` refused every `ldap://` StartTLS connection as being on an unknown port.

## Decision

- The wrapper is the public `KeptOpenConnection` in `Curl.Protocol.Abstractions`, with the connection it passes
  through to as `Plaintext`.
- `CertificateCheckHooks.PortOf` looks up `Plaintext` when it is given a `KeptOpenConnection`.

## Consequences

- ADR-1141 wanted no change to `Curl.Protocol.Abstractions` for an extension. This adds one type and no member to
  an interface; the alternative, a port passed through `ITlsProvider`, would change every provider.
- Another protocol that needs its connection kept open over a failed handshake uses the same type.
