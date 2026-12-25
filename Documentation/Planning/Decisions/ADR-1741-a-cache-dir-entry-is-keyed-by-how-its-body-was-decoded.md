# ADR-1741 — A `--cache-dir` entry is keyed by how its body was decoded

- **Status:** Accepted
- **Date:** 2026-12-22

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-7025.

## Context

The directory holds a body as curl's handler wrote it: decoded under `--compressed`, raw without it. The key did not say
which, so a `--compressed` request was answered with gzip bytes and a plain one with decoded data (fitness finding
EXT-243).

## Decision

`--compressed` (with the encodings it asks for), `--tr-encoding` and each half of `--raw` (content and transfer decoding
off) are part of the key, beside the credentials of ADR-1541. A request with none of them keys as before.

Storing only the raw bytes and decoding on each answer was rejected: the cache would have to repeat curl's decoders and
their failures.

## Consequences

The first request of each decoding goes to the origin and is stored on its own. Invalidation by an unsafe method removes
them all, as they share the target URI's prefix.
