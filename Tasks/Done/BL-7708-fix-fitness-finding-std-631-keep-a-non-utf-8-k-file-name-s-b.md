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
completed: 2027-01-01
---
# BL-7708 — Fix fitness finding STD-631: keep a non-UTF-8 -K file name's bytes in its error message

## Goal

On Linux the -K error message carries the file name's own bytes.

## Context

Surly DockerServerTests/reports/Curl-Fitness-Review-2027-01-01T0150.md (commit 34656a5c1), reviewing v1.0.2; read it with gh api repos/StewartScottRogers/Surly/contents/<path>. The report gives the command, expected and actual.

## Acceptance criteria

- [x] A focused unit test reproduces the finding, failing without the fix and passing with it, or the Notes prove it no longer reproduces.
- [x] The finding's acceptance check in the report is met.

## Notes

Cause: WrappedMessage round-tripped the message through UTF-8, and the config-file refusal was written as UTF-8; both now keep escaped bytes (SurrogateEscapeUtf8). The fix is in CommandLine/Cli and Hosts/Curl (wider than touches). Test: Cgr015StderrEchoTests.RunAsync_ConfigFileWhoseNameIsNotUtf8_ShowsTheNamesOwnBytes (platform-neutral, injected runsOnWindows false); not run on a real Linux.

Stopped 2027-01-01 at the factory's close. Its commits reached GitHub with the factory-close push and have not been through CI. Next: close it when a green CI run covers it (DarkFactory/SessionLanes/Handover.md).

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 9ae3dc7a d3edcb24.
- 2027-01-01: Doing -> Done. CI run 53177861323 passed
