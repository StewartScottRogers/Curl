# ADR-2014 — A failed write to standard output is reported as glibc curl reports it

- **Status:** Accepted
- **Date:** 2026-12-27

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-7504.

## Context

curl writes standard output through C stdio, so what it says about a failed write depends on the C library. Measured
with curl 8.24.0 to `/dev/full`, a body shorter than the stdio buffer gives:

- glibc (a Debian build): `curl: Failed writing body`, exit 23; with `-D -`, `curl: Failed writing headers to -` and
  `curl: (23) client returned ERROR on write of N bytes`.
- musl (`curlimages/curl`, `i81b4u/byo-curl`; finding STD-642): `curl: (23) Failure writing output to destination,
  passed N returned 0`, exit 23.

Both libraries agree on the exit codes, on `-V` and `--help` (exit 0, silent), and on a body that fills the buffer.

## Decision

Curl keeps the glibc text, because the usual Linux curl is a glibc build and so is the `linux-x64` release. STD-642's
two musl-only lines stay different. Everything both libraries agree on is matched.
