# ADR-2001 — The `[DNS]` lines of curl's resolve polls are not written

- **Status:** Accepted
- **Date:** 2026-12-27
- **Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions").

## Context

While curl 8.24.0 waits for an asynchronous resolve under `--trace-config dns` or `all`, every pass of its multi loop
writes `[DNS] cache lookup ... -> 0 not found`, `[DNS] [A+AAAA] resolve incomplete, responses=-, ongoing=2 for H:P`,
`[DNS] [A+AAAA] still waiting Nms for AAAA result` and `[DNS] Curl_conn_connect(block=0) -> 0, done=0`, with
`get Nth result ... dns=0` among them (measured, BL-7454 Notes). The number of passes differs from run to run.

## Decision

Curl writes none of the poll lines. It awaits the resolve once: it does not poll, gets no per-family partial answer and
runs no 25 ms timer for the AAAA answer, so each of these lines would report work it does not do.

The other lines BL-7442 left out name things Curl does and are written: the cache look-up, the resolver's start, the
cached entry, the DoH queries' `probe done`, and the requests for the next address of each family.

## Consequences

A script that counts curl's poll lines sees none from Curl. Should Curl come to resolve the two families separately with
curl's resolution delay, the lines belong back.
