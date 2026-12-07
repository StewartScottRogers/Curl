# ADR-1554 — Off Windows, `--delegation policy` takes the hand-built Kerberos route, because the system GSS-API route cannot ask it

- **Status:** Accepted
- **Date:** 2026-12-07

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-6486 (fitness finding STD-332).

## Context

ADR-0188 decision 4 made the off-Windows system GSS-API route (`NegotiateAuthentication`) ask no
delegation for `policy`, because `NegotiateAuthentication` has `GSS_C_DELEG_FLAG` but no
`GSS_C_DELEG_POLICY_FLAG`. Decision 5 said the hand-built route does honour `policy` (it delegates
when the service ticket carries ok-as-delegate). But `RoutingSecurityContextFactory` offers the
system route first and falls back to the hand-built one only on `NoMechanism`, and a working system
route never answers that, so on Linux and macOS `policy` never reached the code that honours it:
`--delegation policy` sent the same undelegated token as `none`, where MIT GSS-API curl delegates
for an ok-as-delegate service ticket (STD-332). The hand-built route's ticket-flag handling was
checked and is right (RFC 4120 bit 13, `0x00040000` as MIT's ccache stores it, both read from DER
bytes in tests); the flag was never consulted.

## Decision

Off Windows, a Negotiate or Kerberos request with `SecurityDelegation.Policy` is made by the
hand-built route directly. Every other request keeps ADR-0142's order: the system GSS-API route,
falling back to the hand-built one on `NoMechanism`. `always` and `none` are unchanged.

## Consequences

- `--delegation policy` delegates exactly when the service ticket is ok-as-delegate and the
  ticket-granting ticket is forwardable, as MIT does.
- A `policy` request uses the credential cache the hand-built route reads (`FILE:` caches); a cache
  type only the system library reads (KCM, keyring) answers no credentials for `policy`.

## Alternatives considered

- **Map `policy` to full delegation on the system route.** Rejected: ADR-0188's reason stands.
- **Try the hand-built route only after the system route produced a token.** Rejected: the token
  is already sent; the delegation decision is made when the first token is built.
