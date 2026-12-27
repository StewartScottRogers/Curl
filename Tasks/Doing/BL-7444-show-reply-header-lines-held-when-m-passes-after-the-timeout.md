---
id: BL-7444
title: Show reply header lines held when -m passes after the timeout message, as curl 8.24.0 does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests, Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitLibrary, Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitTests]
requirement: none
created: 2026-12-27
completed:
---
# BL-7444 — Show reply header lines held when -m passes after the timeout message, as curl 8.24.0 does

## Goal

Held header lines show in curl's order under -m.

## Context

Found in BL-7401 to BL-7404, measured against curl 8.24.0 on Windows. Measure again before pinning. A whole header line held when -m passes is written by curl to -v after the `Operation timed out` message; Curl writes it before.

## Acceptance criteria

- [ ] Each held whole line appears in -v after the timeout message, as curl 8.24.0 writes it.

## Notes

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 1d4d1914.
