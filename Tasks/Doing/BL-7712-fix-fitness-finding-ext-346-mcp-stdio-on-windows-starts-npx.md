---
id: BL-7712
title: Fix fitness finding EXT-346: mcp+stdio on Windows starts npx and npx.cmd by name
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/Programs, Extended/Protocols/McpClient]
requirement: none
created: 2027-01-01
completed:
---
# BL-7712 — Fix fitness finding EXT-346: mcp+stdio on Windows starts npx and npx.cmd by name

## Goal

On Windows mcp+stdio://localhost/npx and .../npx.cmd both start npx.cmd from PATH.

## Context

Surly DockerServerTests/reports/Curl-Fitness-Review-2027-01-01T0647.md (commit db80dd30b), reviewing v1.0.2, finding EXT-346 (Medium). BL-7711 gave the search of PATH; it adds only .exe to a name.

## Acceptance criteria

- [ ] A focused unit test reproduces the finding, failing without the fix and passing with it.
- [ ] Both commands of the report list the tools of a local server and exit 0.
- [ ] An argument unsafe for cmd.exe is refused when a name without an extension is found to be a batch file.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: f0a8beaf f2d9d2d8 86c5846e.
