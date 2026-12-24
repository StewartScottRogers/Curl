---
id: BL-7299
title: Write the Connection timed out line once when -m ends an --http3 race
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary]
requirement: none
created: 2026-12-24
completed:
---
# BL-7299 — Write the Connection timed out line once when -m ends an --http3 race

## Goal

`--http3 -m` against a silent server writes one timeout line, as curl does.

## Context

Seen on Windows, 2026-12-24, `--http3 -sSv -k -m 1` with UDP and TCP silent: curl 8.24.0 writes `Connection timed out after 1015 milliseconds` once. Curl writes the line for each attempt (1000, then 980 milliseconds). Error and exit code agree.

## Acceptance criteria

- [ ] A unit test pins one line.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: fcb017d3 c271975f.
