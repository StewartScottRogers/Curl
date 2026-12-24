---
id: BL-7351
title: Send an MCP stdio server's standard error where --stderr points
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/McpClient, Hosts/Curl/Curl.Console]
requirement: none
created: 2026-12-24
completed:
---
# BL-7351 — Send an MCP stdio server's standard error where --stderr points

## Goal

With `--stderr`, what an MCP stdio server writes to its standard error goes where `--stderr` points.

## Context

Found checking BL-7340. `McpServerProcessStarter` starts the server with `RedirectStandardError = false`, so it inherits the process's real standard error. Read from the code, not measured.

## Acceptance criteria

- [ ] A unit test shows the server's standard error bytes in the `--stderr` file, and on the process's standard error without the option.

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: e04b1514.
