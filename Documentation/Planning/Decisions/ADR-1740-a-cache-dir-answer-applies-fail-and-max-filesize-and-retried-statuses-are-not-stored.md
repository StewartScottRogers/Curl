# ADR-1740 — A `--cache-dir` answer applies `-f` and `--max-filesize`, and a status `--retry` retries is not stored

- **Status:** Accepted
- **Date:** 2026-12-22

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-7024.

## Context

A response answered from the directory never reaches curl's HTTP handler, so it exited 0 whatever `-f`,
`--fail-with-body` or `--max-filesize` said, and a stored 503 answered every attempt of `--retry` (fitness finding
EXT-242).

## Decision

A stored response written from the directory, fresh or selected by a 304, ends as the same response fetched would:

- `-f` with a status of 400 or above: the head, no body, exit 22.
- `--max-filesize` below the stored `Content-Length`: the head, no body, exit 63. With no `Content-Length`, the body up
  to the limit, then exit 63.
- `--fail-with-body` with a status of 400 or above: the head and body, exit 22.

A response with status 408, 429, 500, 502, 503, 504, 522 or 524, the statuses `--retry` retries, is not stored. RFC 9111
allows storing one that states a freshness lifetime, but never requires it, and not storing means a retry reaches the
origin without the cache having to know `--retry` was given.

## Consequences

A server's `max-age` on such a status is not honoured: each request for it goes to the origin. An earlier stored
response for the same key stays, as one of these statuses says nothing about it.
