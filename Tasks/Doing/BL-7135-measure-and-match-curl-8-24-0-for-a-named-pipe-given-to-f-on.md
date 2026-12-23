---
id: BL-7135
title: Measure and match curl 8.24.0 for a named pipe given to -F on Windows
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Core/Curl.Core.UnitLibrary/Multipart]
requirement: none
created: 2026-12-23
completed:
---
# BL-7135 — Measure and match curl 8.24.0 for a named pipe given to -F on Windows

## Goal

A named pipe given to `-F name=@<pipe>` on Windows gets the exit code, stderr and request bytes curl 8.24.0 gives.

## Context

Found during BL-7043. Measured once, Windows: curl 8.24.0 refused a named pipe (also a multi-instance one) under `-F` with exit 26, where ADR-0097 sends its contents. Curl's own answer was not re-measured beside it.

## Acceptance criteria

- [ ] A test pins the answer re-measured from curl 8.24.0 for a named pipe under `-F`, and ADR-0097 (or an ADR that supersedes it) agrees with it.

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: b92e68a6.
