# ADR-1871 — A 304 that does not select the stored response is asked again without the cache's condition

- **Status:** Accepted
- **Date:** 2026-12-23

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-7183. Amends ADR-1683.

## Context

`--cache-dir` passed on a 304 whose `ETag` or `Last-Modified` contradicts the stored one. The user had sent no
condition, so `-o` was left empty with exit 0 (fitness finding EXT-290). A server comparing "not modified since"
answers so after a file is rolled back to an older copy. RFC 9111 §4.3.3 and §4.3.4 do not let that 304 be used
for the stored response.

## Decision

- When a 304 does not select the stored response, the request had no `If-None-Match` or `If-Modified-Since` of its
  own and the cache added one, the request is sent again without the cache's condition. Only the second response
  is written (body, `-i`, `-D`), stored when §3 allows, and reported.
- A request with its own condition still has the 304 passed on: it may answer that condition.
- A second 304, to the unconditional request, is passed on; the request is not sent a third time.

## Consequences

Such a transfer makes two requests, and `-v` shows both.
