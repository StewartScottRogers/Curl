# ADR-1762: an `oci://` redirect on the registry's own origin keeps the token

- Status: Accepted
- Date: 2026-12-22
- Decided by Claude under Stewart's delegation

## Context

ADR-1093 followed every redirect without the token. A registry that redirects a pull to another path on itself,
which needs the same token, then answered 401 and the pull ended with exit 67 (EXT-258, BL-7036).

## Decision

A redirected request carries the `Authorization` the registry's challenge was answered with while its target has
the scheme, host and port of the URL first asked. Any other target gets none, as before; one that leads back to
that origin gets it again.

## Rejected

Answering a 401 at the redirect target: it sends a second request and fetches a second token for a header
already held.
