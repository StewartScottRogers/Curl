---
id: BL-7706
title: Fix fitness finding STD-653: count two connects when a proxy closes after 407 and then refuses
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking]
requirement: none
created: 2027-01-01
completed: 2027-01-01
---
# BL-7706 — Fix fitness finding STD-653: count two connects when a proxy closes after 407 and then refuses

## Goal

%{num_connects} prints 2 in all three proxy behaviours of the finding.

## Context

Surly DockerServerTests/reports/Curl-Fitness-Review-2027-01-01T0150.md (commit 34656a5c1), reviewing v1.0.2; read it with gh api repos/StewartScottRogers/Surly/contents/<path>. The report gives the command, expected and actual.

## Acceptance criteria

- [x] A focused unit test reproduces the finding, failing without the fix and passing with it, or the Notes prove it no longer reproduces.
- [x] The finding's acceptance check in the report is met.

## Notes

Cause: NumberedConnectFailure dropped ConnectResult.ReconnectCount from a failed connect, and the HTTP handler's failed-connect report did not add it. A redial that never connected is still not counted (BL-7644). Tests: TcpConnectorTests (FitnessStd377Tests.cs, the finding's three proxy answers) and RedialedConnectFailureCountTests. The built curl, against a loopback mock proxy on Windows, prints [2] with exit 7, 56 and 8.

Stopped 2027-01-01 at the factory's close. Its commits reached GitHub with the factory-close push and have not been through CI. Next: close it when a green CI run covers it (DarkFactory/SessionLanes/Handover.md).

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 9ae3dc7a d3edcb24.
- 2027-01-01: Doing -> Done. CI run 53177861323 passed
