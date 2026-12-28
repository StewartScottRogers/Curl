---
id: BL-7540
title: Write curl's chunked decoder lines under --trace-config write
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitLibrary/ClientWriterTraceEvents.cs]
requirement: none
created: 2026-12-28
completed:
---
# BL-7540 — Write curl's chunked decoder lines under --trace-config write

## Goal

--trace-config write prints curl 8.24.0's chunked-decoder lines for a chunked response, and traces the decoded bytes as the body.

## Context

Seen in BL-7523: for a chunked response curl writes `[WRITE] looking for transfer decoder: chunked`, `added transfer decoder` and `http_chunked` lines; Curl writes none and traces the raw chunk bytes (16) where curl's body line is the decoded 6. Start at `Transfer/Engine/Curl.Engine.UnitLibrary/ClientWriterTraceEvents.cs`; measure with `--trace-config read,write -v` on a loopback server.

## Acceptance criteria

- [ ] A unit test pins the [WRITE] lines of a chunked response as curl 8.24.0 writes them.
- [ ] Changed libraries stay inside the four quality gates.

## Notes

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 4e999220 aa16e487.
