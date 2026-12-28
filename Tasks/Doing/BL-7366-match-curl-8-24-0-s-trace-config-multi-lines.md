---
id: BL-7366
title: Match curl 8.24.0's --trace-config multi lines
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console, Hosts/Curl/Curl.Console.UnitTests]
requirement: none
created: 2026-12-24
completed:
---
# BL-7366 — Match curl 8.24.0's --trace-config multi lines

## Goal

Curl's --trace-config multi lines for a plain and an h2c transfer match curl 8.24.0's.

## Context

Seen in BL-7335 with curl 8.24.0 on Windows, --http2-prior-knowledge -v --trace-config multi: curl writes 'xfer_setup: want_recv=1, want_send=1' (Curl: recv_idx=0, send_idx=0), 'connected [CHAIN][DNS][SETUP][HTTP/2][HAPPY-EYEBALLS][TCP]<fd=N>' and 'reduced to [CHAIN][HTTP/2][TCP]<fd=N>', and no 'cf_setup_connect' lines. MultiStateTraceEvents.cs holds 8.21.0's wording.

## Acceptance criteria

- [ ] Notes hold curl 8.24.0's lines for both transfers, Curl's match apart from times and descriptors, and unit tests pin them, inside the quality gates.

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 60181e31.
