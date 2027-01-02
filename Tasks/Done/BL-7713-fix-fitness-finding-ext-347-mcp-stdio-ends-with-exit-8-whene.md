---
id: BL-7713
title: Fix fitness finding EXT-347: mcp+stdio ends with exit 8 whenever the server exits before answering
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Extended/Protocols/McpClient]
requirement: none
created: 2027-01-01
completed: 2027-01-01
---
# BL-7713 — Fix fitness finding EXT-347: mcp+stdio ends with exit 8 whenever the server exits before answering

## Goal

A server that exits before it reads or answers a request always ends the transfer with exit 8.

## Context

Surly DockerServerTests/reports/Curl-Fitness-Review-2027-01-01T0647.md (commit db80dd30b), reviewing v1.0.2, finding EXT-347 (Low). The IOException of a write to the closed pipe is not mapped. Also seen on Windows with whoami.

## Acceptance criteria

- [x] A focused unit test reproduces the finding, failing without the fix and passing with it.
- [x] The report's loop of 40 runs of mcp+stdio://localhost/true on Linux prints exit 8 forty times.

## Notes

Cause: an `IOException` from writing to the exited server was not mapped. `McpStdioSession` now throws `McpServerExitedException` for it, with the text a closed standard output gives (ADR-1074). On Linux in a container the loop of 40 printed exit 2 forty times before the fix and exit 8 forty times after. Commit: `fix(mcp): BL-7713`.

Stopped 2027-01-01 at the factory's close. Its commits reached GitHub with the factory-close push and have not been through CI. Next: close it when a green CI run covers it (DarkFactory/SessionLanes/Handover.md).

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: f0a8beaf e7646aab.
- 2027-01-01: Doing -> Done. CI run 53177861323 passed
