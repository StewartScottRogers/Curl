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
completed: 2026-12-27
---
# BL-7443 — Keep a last reply header line that ends in a lone carriage return, as curl 8.24.0 does

## Goal

A last header line ending in a lone CR is kept.

## Context

Found in BL-7401 to BL-7404, measured against curl 8.24.0 on Windows. Measure again before pinning. A reply head closed after a last line `A: 1\r` or `Location: /b\r` (no LF): curl keeps it in -D and counts it in num_headers over http and ws; Curl drops it. The same holds when -m passes.

## Acceptance criteria

- [x] Both lines give curl 8.24.0's -D file and num_headers over http and ws, closed and timed out.

## Notes

A header line ending in a lone CR joins the head, closed or timed out; a colon-less one draws `Invalid response header`, and after a 1xx head the close is exit 52. Commit: 'fix(http,ws): BL-7447 BL-7443 BL-7444 frame, keep and order a cut reply head's lines as curl does' (one commit: the three share the reply head readers). Compared with curl 8.24.0 through curl.exe on Windows and the linux-x64 build in a container without network. ADR-1980 and ADR-1981 updated.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 9b020803.
- 2026-12-27: Doing -> Done. CI run 52124707912 passed
