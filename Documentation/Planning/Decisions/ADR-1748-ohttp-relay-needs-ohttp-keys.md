# ADR-1748: --ohttp-relay needs --ohttp-keys, so the target is never contacted behind the user's back

- Status: Accepted
- Date: 2026-12-22
- Decided by Claude under Stewart's delegation (fitness finding EXT-259, BL-7037). Amends ADR-1157 and ADR-1702.

## Context

Under ADR-1157, `--ohttp-relay` without `--ohttp-keys` fetched the key configuration with a GET from the target origin's
`/.well-known/ohttp-gateway` (RFC 9540). That request goes from the client to the target, so the target saw the client's
address, which the relay is there to hide (RFC 9458 section 1), and nothing in the help said so.

## Decision

- **It fails closed.** `--ohttp-relay` without `--ohttp-keys` is a command line error (exit 2, `--ohttp-relay needs
  --ohttp-keys`), as `--ohttp-keys` without `--ohttp-relay` already is. No server is contacted.
- **No implicit discovery.** A user whose target is its own gateway names its well-known URI:
  `--ohttp-keys https://target/.well-known/ohttp-gateway`.
- **The help says who sees what**: `--ohttp-keys` says an `http(s)` URL is fetched directly, not through the relay, so
  that server sees the client's address.

A warning in the help alone was rejected: a script that leaves the option out would still give its address away.
Fetching the keys through the relay was rejected: a relay forwards encapsulated requests only (RFC 9458 section 5).

## Consequences

A command line that relied on the implicit fetch now exits 2 and must add `--ohttp-keys`.
