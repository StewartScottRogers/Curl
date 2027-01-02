---
id: BL-7731
title: Fix fitness finding EXT-358: --npipe and --vm-socket refuse a UDP transfer instead of sending it over IP
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Extended/Features/NamedPipe, Extended/Features/VirtualMachineSocket]
requirement: none
created: 2027-01-01
completed:
---
# BL-7731 — Fix fitness finding EXT-358: --npipe and --vm-socket refuse a UDP transfer instead of sending it over IP

## Goal

No datagram leaves over IP when --npipe or --vm-socket is given.

## Context

Surly DockerServerTests/reports/Curl-Fitness-Review-2027-01-01T1739.md (commit f190f8370), reviewing v1.0.3 on Windows and Linux; it gives the repro, likely location and acceptance check. Read it with gh api repos/StewartScottRogers/Surly/contents/<path>.

## Acceptance criteria

- [ ] A focused unit test fails without the fix and passes with it.
- [ ] The finding's acceptance check in the report is met.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 0fa67024 d3edcb24.
