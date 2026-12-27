# ADR-1965: `-v` shows the unfinished and dropped lines of a reply head cut off by the peer's close

- **Status:** Accepted
- **Date:** 2026-12-25

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-7139. It amends ADR-1778.

## Context

Measured with curl 8.24.0's official Windows build through `Record-CurlExchange.ps1`, over `ws` and HTTP/1.1: a line
that the peer's close leaves outside the head still reaches `-v`, though not `-D` or `%{num_headers}`.

## Decision

Curl does the same:

- An unfinished last line is shown as received, with no line ending.
- A whole last line with no colon that nothing followed ends the transfer as ADR-1778 ends a cut head (over HTTP/1.1 too,
  no longer exit 8); `-v` shows it and then `Invalid response header`.
- A header an unfinished folded line would have continued is shown without its line ending.
- Over HTTP/1.1 a lone carriage return after a `1xx` head is shown before the empty reply.

To know which of these applies, the HTTP reader reads past a colon-less header line until the next line starts or the peer
closes.

## Consequences

- A server that sends a colon-less header line and holds the connection open is waited for, as curl waits (exit 28 under
  `-m`), instead of being refused at once.