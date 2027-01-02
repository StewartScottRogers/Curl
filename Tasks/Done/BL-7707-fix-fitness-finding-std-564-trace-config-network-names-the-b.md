---
id: BL-7707
title: Fix fitness finding STD-564: --trace-config network names the bound local address
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Engine, Transfer/Networking]
requirement: none
created: 2027-01-01
completed: 2027-01-01
---
# BL-7707 — Fix fitness finding STD-564: --trace-config network names the bound local address

## Goal

The TCP local address line names the bound address and port, as curl does.

## Context

Surly DockerServerTests/reports/Curl-Fitness-Review-2027-01-01T0150.md (commit 34656a5c1), reviewing v1.0.2; read it with gh api repos/StewartScottRogers/Surly/contents/<path>. The report gives the command, expected and actual.

## Acceptance criteria

- [x] A focused unit test reproduces the finding, failing without the fix and passing with it, or the Notes prove it no longer reproduces.
- [x] The finding's acceptance check in the report is met.

## Notes

Cause: the trace wrote the local address as the socket opened, before .NET can tell it. ADR-2049: lines after cf_socket_open are held until the dial ends. Tests: ConnectAttemptTraceEventsTests. The built curl on Windows writes 'local address 127.0.0.1 port <port>'; measured curl 8.24.0 writes the same, with no trailing dots. Not changed: a refused attempt still says port 0 (curl's Windows build names the bound port), and the CONNECTTIMEOUT expires-in pair still comes earlier than curl's (filed).

Stopped 2027-01-01 at the factory's close. Its commits reached GitHub with the factory-close push and have not been through CI. Next: close it when a green CI run covers it (DarkFactory/SessionLanes/Handover.md).

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 9ae3dc7a d3edcb24.
- 2027-01-01: Doing -> Done. CI run 53177861323 passed
