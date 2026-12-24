# ADR-1683 — A 304 with no validator selects the stored response the cache asked about

- **Status:** Accepted
- **Date:** 2026-12-22

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-6985.

## Context

`--cache-dir` revalidates a stored response with `If-None-Match` and `If-Modified-Since`. RFC 9110 §15.4.5 lists `ETag`
among the fields a 304 must repeat but not `Last-Modified`, and some servers (Python's `http.server`) send neither.
RFC 9111 §4.3.4, read strictly, lets a 304 with no validator update a stored response only when that response has none
either. The cache followed that and passed the 304 on: an empty body, status 304, exit 0 (fitness finding EXT-232).

## Decision

A 304 with no `ETag` and no `Last-Modified` selects the stored response. The cache keeps one response per key and built
the condition from it, so the 304 says that response is current (RFC 9110 §15.4.5). It is updated and written as any
selected response is (§4.3.4, §3.2).

Two cases still do not select it (ADR-1871 says when such a 304 is asked again rather than passed on):

- its `ETag` or `Last-Modified` contradicts the stored one;
- it has no validator, the stored response has one, and the request carries its own `If-None-Match` or
  `If-Modified-Since`: the 304 may answer that condition.

A request's `max-age` (§5.2.1.1) also makes a fresh stored response older than it revalidate; `max-age=0` always does.

## Consequences

A server that sends a validator-less 304 for a changed representation has the old body served. Such a 304 answers the
cache's own condition falsely, which no cache can detect.
