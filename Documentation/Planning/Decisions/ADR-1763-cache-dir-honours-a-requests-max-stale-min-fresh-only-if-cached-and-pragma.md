# ADR-1763: --cache-dir honours a request's max-stale, min-fresh, only-if-cached and Pragma: no-cache

- Status: Accepted
- Date: 2026-12-22
- Decided by Claude under Stewart's delegation (BL-7078). Extends ADR-1069 and ADR-1683.

## Context

Of a request's cache directives (RFC 9111 §5.2.1), `--cache-dir` honoured `no-cache` and `max-age`. `max-stale`,
`min-fresh`, `only-if-cached` and `Pragma: no-cache` had no effect.

## Decision

- **`max-stale[=N]`** reuses a stored response that has been stale for no more than N seconds, or for any time without a
  value, without contacting the origin. Never one whose response says `no-cache` or `must-revalidate` (§4.2.4). A value
  that is not delta-seconds accepts no staleness. `max-age` still limits the age.
- **`min-fresh=N`** reuses a stored response only when it stays fresh for at least N more seconds.
- **`only-if-cached`** never contacts the origin. When no stored response may be reused, the answer is
  `HTTP/1.1 504 Gateway Timeout` with `Content-Length: 0` and no body (§5.2.1.7): exit 0, or 22 under `-f`, as for a 504
  from a server.
- **`Pragma: no-cache`** counts as `Cache-Control: no-cache` when the request has no `Cache-Control` field. RFC 9111 §5.4
  deprecates `Pragma`; this is the rule RFC 7234 §5.4 gave it, and it can only cause a revalidation, never a reuse.
- **Scope.** The directives apply to the requests the cache handles (ADR-1069: a plain `http` or `https` GET of the
  whole resource). A `HEAD`, range, upload or other request goes to the origin as before.

## Consequences

`--retry` retries a 504, so `--retry` with `only-if-cached` and nothing stored waits out its retries, all answered from
the directory.
