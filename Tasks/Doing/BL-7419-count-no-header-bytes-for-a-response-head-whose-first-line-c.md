---
id: BL-7419
title: Count no header bytes for a response head whose first line could not be written
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpResponseHeadReader.cs]
requirement: none
created: 2026-12-26
completed:
---
# BL-7419 — Count no header bytes for a response head whose first line could not be written

## Goal

`%{size_header}` and `%{num_headers}` are 0, as with curl 8.24.0, when the output fails on the first line of a response head.

## Context

Measured by session lane 3 on 2026-12-26 on Windows with `-sS -i -o <a path whose folder is missing> -w "%{http_code} %{size_header} %{num_headers} %{exitcode}"` against a server that sends a `103` with one header and then a `200`:
curl gives `103 0 0 23`, Curl gives `103 40 1 23`. curl counts each header line once it is written, Curl the whole head. `-v` differs for the same reason: curl shows only `< HTTP/1.1 103 Early Hints` before the failure, Curl the whole head.

## Acceptance criteria

- [ ] The case above, the same with a `200` alone, and an output that fails on a later line are measured with curl 8.24.0, and Curl gives the same `-w` values and `-v` lines.
- [ ] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins it (ADR-0482).
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-26: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: c307bc65 40307d67 c271975f.
