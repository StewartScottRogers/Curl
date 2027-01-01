---
id: BL-7711
title: Fix fitness finding EXT-345: start programs by name from PATH only, never the current directory
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/Programs, Extended/Protocols/McpClient, Extended/Protocols/Plugin, Extended/Features/OsCredentialStore]
requirement: none
created: 2027-01-01
completed:
---
# BL-7711 — Fix fitness finding EXT-345: start programs by name from PATH only, never the current directory

## Goal

mcp+stdio, the OS credential store and curl-proto helpers never run a program from the current directory.

## Context

Surly DockerServerTests/reports/Curl-Fitness-Review-2027-01-01T0647.md (commit db80dd30b), reviewing v1.0.2, finding EXT-345 (High, security): mcp+stdio:// runs a program from the current directory ahead of PATH. The report gives the commands, expected and actual.

## Acceptance criteria

- [ ] A focused unit test reproduces the finding, failing without the fix and passing with it.
- [ ] The report acceptance check is met: no planted file runs, a name only in the current directory ends with exit 7, a name on PATH runs from its full path.
- [ ] Every other place Curl starts a program by name was checked for the same lookup, and the Notes name each one.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: f0a8beaf ee53bda4 bc6dcb26.
