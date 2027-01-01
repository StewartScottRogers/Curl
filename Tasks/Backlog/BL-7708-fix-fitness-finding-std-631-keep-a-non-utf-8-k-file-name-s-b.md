---
id: BL-7708
title: Fix fitness finding STD-631: keep a non-UTF-8 -K file name's bytes in its error message
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [CommandLine/Cli]
requirement: none
created: 2027-01-01
completed:
---
# BL-7708 — Fix fitness finding STD-631: keep a non-UTF-8 -K file name's bytes in its error message

## Goal

On Linux the -K error message carries the file name's own bytes.

## Context

Surly DockerServerTests/reports/Curl-Fitness-Review-2027-01-01T0150.md (commit 34656a5c1), reviewing v1.0.2; read it with gh api repos/StewartScottRogers/Surly/contents/<path>. The report gives the command, expected and actual.

## Acceptance criteria

- [ ] A focused unit test reproduces the finding, failing without the fix and passing with it, or the Notes prove it no longer reproduces.
- [ ] The finding's acceptance check in the report is met.

## Notes

## Log

- 2027-01-01: Created.
