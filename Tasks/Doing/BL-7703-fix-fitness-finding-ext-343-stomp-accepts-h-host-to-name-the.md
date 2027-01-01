---
id: BL-7703
title: Fix fitness finding EXT-343: stomp accepts -H host: to name the virtual host
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Extended/Protocols/Stomp]
requirement: none
created: 2027-01-01
completed:
---
# BL-7703 — Fix fitness finding EXT-343: stomp accepts -H host: to name the virtual host

## Goal

stomp sends host: as given by -H in its CONNECT frame and exits 0.

## Context

Surly DockerServerTests/reports/Curl-Fitness-Review-2027-01-01T0150.md (commit 34656a5c1), reviewing v1.0.2; read it with gh api repos/StewartScottRogers/Surly/contents/<path>. The report gives the command, expected and actual.

## Acceptance criteria

- [ ] A focused unit test reproduces the finding, failing without the fix and passing with it, or the Notes prove it no longer reproduces.
- [ ] The finding's acceptance check in the report is met.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 9ae3dc7a d3edcb24.
