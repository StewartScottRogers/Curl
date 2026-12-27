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
completed: 2026-12-27
---
# BL-7444 — Show reply header lines held when -m passes after the timeout message, as curl 8.24.0 does

## Goal

Held header lines show in curl's order under -m.

## Context

Found in BL-7401 to BL-7404, measured against curl 8.24.0 on Windows. Measure again before pinning. A whole header line held when -m passes is written by curl to -v after the `Operation timed out` message; Curl writes it before.

## Acceptance criteria

- [x] Each held whole line appears in -v after the timeout message, as curl 8.24.0 writes it.

## Notes

A line no later byte showed whole is shown after the timeout message. curl's order does not depend on timing: 80 of 80 repeated runs (4 cases, http and ws, 10 each) gave the same output on Linux. Commit: 'fix(http,ws): BL-7447 BL-7443 BL-7444 frame, keep and order a cut reply head's lines as curl does' (one commit: the three share the reply head readers). Compared with curl 8.24.0 through curl.exe on Windows and the linux-x64 build in a container without network. ADR-1980 and ADR-1981 updated.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 1d4d1914.
- 2026-12-27: Doing -> Done. CI run 52124707912 passed
