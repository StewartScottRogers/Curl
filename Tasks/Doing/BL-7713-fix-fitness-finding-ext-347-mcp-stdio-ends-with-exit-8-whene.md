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
completed:
---
# BL-7713 — Fix fitness finding EXT-347: mcp+stdio ends with exit 8 whenever the server exits before answering

## Goal

A server that exits before it reads or answers a request always ends the transfer with exit 8.

## Context

Surly DockerServerTests/reports/Curl-Fitness-Review-2027-01-01T0647.md (commit db80dd30b), reviewing v1.0.2, finding EXT-347 (Low). The IOException of a write to the closed pipe is not mapped. Also seen on Windows with whoami.

## Acceptance criteria

- [ ] A focused unit test reproduces the finding, failing without the fix and passing with it.
- [ ] The report's loop of 40 runs of mcp+stdio://localhost/true on Linux prints exit 8 forty times.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: f0a8beaf e7646aab.
