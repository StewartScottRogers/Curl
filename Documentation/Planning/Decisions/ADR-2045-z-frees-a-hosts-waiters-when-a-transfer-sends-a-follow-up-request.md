# ADR-2045 — -Z frees a host's waiting transfers when a transfer sends a follow-up request

- Status: Accepted
- Date: 2026-12-30
- Task: BL-7642
- Decided by Claude under Stewart's delegation.

## Context

Under `-Z` without `--parallel-immediate`, `ParallelHostQueue` holds a host's later `http://` transfers until
a transfer ends (BL-520, ADR-0937). curl 8.24.0 also retries its pending transfers when a transfer sends its
request again on the same handle. Measured on Windows with `Record-CurlExchange.ps1 -ServeConcurrently`,
the second answers delayed by 500 ms: for a proxy Digest 407, an origin Digest 401, a `--proxy-anyauth`
Basic 407 and a `-L` 302, curl opens a second connection for the next URL as the follow-up request is sent,
and with three URLs a second and a third. Curl opened one connection and sent the next URL on it.

## Decision

A `-Z` transfer's events go through `FollowUpRequestReportingTransferEvents`: the first
`Request completely sent off` (or `upload completely sent off: N bytes`) line after an
`Issue another request to this URL` line calls `ParallelHostQueue.NoteFollowUpRequestSent`, which frees
every host's transfers still waiting for that host's first to end. The first connection is then in use,
so each freed transfer opens its own.

## Consequences

- The five measured exchanges open the same connections, in the same request order, as curl.
- `--retry` is unchanged: the failed attempt ends first, so the next URL reuses its connection, as in curl.
- A `CONNECT` retried inside the connector writes neither line pair and frees nothing.
