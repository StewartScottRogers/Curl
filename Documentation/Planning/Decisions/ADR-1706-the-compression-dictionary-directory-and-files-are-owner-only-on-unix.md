# ADR-1706 — The `--compression-dictionary` directory and files are owner-only on Unix

- **Status:** Accepted
- **Date:** 2026-12-22

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-6996.

## Context

Fitness finding EXT-255: a stored dictionary is a response body, possibly a private one, and was stored `0644` in a
`0755` directory.

## Decision

As `--cache-dir` (ADR-1594): where the operating system has Unix permissions, a directory the store creates is `0700`
and every file it writes is `0600`. Each file is written to a new `0600` temporary file that is moved over the old
one, so a file an earlier version left `0644` is replaced by a `0600` one the next time it is stored. A directory
that already exists keeps its mode: the user named it, and it may hold other things.

## Consequences

Windows is unchanged. Dictionaries an earlier version stored and that are not stored again keep their mode.