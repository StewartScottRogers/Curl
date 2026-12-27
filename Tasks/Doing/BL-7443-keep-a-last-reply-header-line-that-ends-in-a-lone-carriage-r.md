---
id: BL-7443
title: Keep a last reply header line that ends in a lone carriage return, as curl 8.24.0 does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests, Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitLibrary, Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitTests]
requirement: none
created: 2026-12-27
completed:
---
# BL-7443 — Keep a last reply header line that ends in a lone carriage return, as curl 8.24.0 does

## Goal

A last header line ending in a lone CR is kept.

## Context

Found in BL-7401 to BL-7404, measured against curl 8.24.0 on Windows. Measure again before pinning. A reply head closed after a last line `A: 1\r` or `Location: /b\r` (no LF): curl keeps it in -D and counts it in num_headers over http and ws; Curl drops it. The same holds when -m passes.

## Acceptance criteria

- [ ] Both lines give curl 8.24.0's -D file and num_headers over http and ws, closed and timed out.

## Notes

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 9b020803.
