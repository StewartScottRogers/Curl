# ADR-2047: STOMP takes -H host: and content-type: and refuses any other header

- Status: Accepted
- Date: 2027-01-01
- Decided by Claude under Stewart's delegation (BL-7703, fitness finding EXT-343)

## Context

ADR-2006 made composition refuse `-H` for a handler that does not declare it. `stomp` did not declare it, so the
`-H "host: ..."` of ADR-1285 and the `-H "content-type: ..."` of ADR-1220 were refused with exit 4.

## Decision

- `stomp` and `stomps` declare `-H` as understood.
- The handler itself refuses, with exit 4 and before connecting, any user `-H` other than `host`, `content-type` and
  the `Accept: application/json` line `--json` adds, because no frame carries it:
  `stomp:// does not support -H/--header other than host: and content-type:`.
- Headers a transfer hook added stay unsent without a refusal (ADR-1556).

## Consequences

This replaces ADR-1220's rule that other `-H` headers are left off the frame without a word.
