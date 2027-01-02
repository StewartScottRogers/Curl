---
id: BL-7703
title: Fix fitness finding EXT-343: stomp accepts -H host: to name the virtual host
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Extended/Protocols/Stomp, Extended/Composition/Curl.Extension.Composition.UnitTests/RequestOptionDeclarationTests.cs]
requirement: none
created: 2027-01-01
completed: 2027-01-01
---
# BL-7703 — Fix fitness finding EXT-343: stomp accepts -H host: to name the virtual host

## Goal

stomp sends host: as given by -H in its CONNECT frame and exits 0.

## Context

Surly DockerServerTests/reports/Curl-Fitness-Review-2027-01-01T0150.md (commit 34656a5c1), reviewing v1.0.2; read it with gh api repos/StewartScottRogers/Surly/contents/<path>. The report gives the command, expected and actual.

## Acceptance criteria

- [x] A focused unit test reproduces the finding, failing without the fix and passing with it, or the Notes prove it no longer reproduces.
- [x] The finding's acceptance check in the report is met.

## Notes

Cause: ADR-2006 refuses `-H` for handlers that do not declare it, and stomp did not. Stomp now declares it and refuses itself any header but `host`, `content-type` and --json's `Accept` (ADR-2047). Reproduced and proved by FitnessExt343Tests over a scripted connection. Commit: `fix(stomp): BL-7703`.

Stopped 2027-01-01 at the factory's close. Its commits reached GitHub with the factory-close push and have not been through CI. Next: close it when a green CI run covers it (DarkFactory/SessionLanes/Handover.md).

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 9ae3dc7a d3edcb24.
- 2027-01-01: Doing -> Done. CI run 53177861323 passed
