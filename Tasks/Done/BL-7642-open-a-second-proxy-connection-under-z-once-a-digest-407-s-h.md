---
id: BL-7642
title: Open a second proxy connection under -Z once a Digest 407's headers arrive, as curl does
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Hosts/Curl/Curl.Console]
requirement: none
created: 2026-12-30
completed: 2026-12-30
---
# BL-7642 — Open a second proxy connection under -Z once a Digest 407's headers arrive, as curl does

## Goal

Under `-Z`, two transfers through one Digest proxy open as many connections to it as curl 8.24.0 does.

## Context

Found in BL-7629. Measured with curl 8.24.0 on Windows: `-Z --proxy-digest -U u:p -x P http://h/1 http://h/2`, the proxy answering a keep-alive 407
then 200s on one connection. curl waits for the first connection ("CURLOPT_PIPEWAIT is set"), and once the 407's headers arrive opens a second one
for `/2`. Curl sends `/2` on the first connection. The recorder serves one connection at a time and answered at once, so whether Curl would also
reuse when the 200 is slow is not measured: measure that first (the recorder may need to serve two connections at once).

## Acceptance criteria

- [x] For that exchange with a delayed 200, Curl opens as many proxy connections as curl 8.24.0, pinned by a unit test.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Session lane 2, 2026-12-30. Reproduced against curl 8.24.0 with the 200 delayed 500 ms (`Record-CurlExchange.ps1 -ServeConcurrently`, added here): curl opened 2
connections, Curl 1. The same held for an origin Digest 401, a --proxy-anyauth Basic 407 and a -L 302 (three URLs under Digest: 3 connections against 2).
Cause: the -Z host queue freed waiting transfers only when a transfer ended; curl also retries them when a follow-up request is sent. Fixed (ADR-2045);
all five exchanges, and --retry, now open the same connections in the same request order as curl. Linux was not measured. Curl.Console gates: 100/100,
0 failing. Console, Conformance and Extended conformance unit tests pass.

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: 717eb6e1 c271975f.
- 2026-12-30: Doing -> Done. CI run 52799682607 passed
