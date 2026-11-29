---
id: BL-6132
title: Fix flaky test Cgr223Tests ReadAsync_AfterTheServerSendsGarbageRecords_FailsWithTheAlertText under a loaded fast run
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Networking.UnitTests/Cgr223Tests.cs]
requirement: none
created: 2026-11-28
completed:
---
# BL-6132 — Fix flaky test Cgr223Tests ReadAsync_AfterTheServerSendsGarbageRecords_FailsWithTheAlertText under a loaded fast run

## Goal

The test passes reliably in a loaded fast run.

## Context

Seen 2026-11-28 during BL-6116: `Curl.Networking.UnitTests` failed this one test (230 ms) in a full fast
run on a machine with other lanes building; it passed alone straight after. BL-4655 fixed an earlier flake
of the same test, so start with what that task changed.

## Acceptance criteria

- [ ] The cause of the failure is named under Notes and removed from the test (or the code it exposes).
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-28: Created.
- 2026-11-28: Backlog -> Doing. Criteria at claim: 21fb5c2b 3d836d5e.
