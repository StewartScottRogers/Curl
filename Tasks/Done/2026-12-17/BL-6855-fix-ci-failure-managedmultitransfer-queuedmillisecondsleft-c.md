---
id: BL-6855
title: Fix CI failure: ManagedMultiTransfer.QueuedMillisecondsLeft complexity 12 and branch 91.67% on the Windows quality gate
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitLibrary/ManagedMultiTransfer.Start.cs, Transfer/Engine/Curl.Engine.UnitTests]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6855 — Fix CI failure: ManagedMultiTransfer.QueuedMillisecondsLeft complexity 12 and branch 91.67% on the Windows quality gate

## Goal

`ManagedMultiTransfer.QueuedMillisecondsLeft` passes the Windows quality gate: complexity at most 10 and every branch covered, with no behaviour change.

## Context

CI run 49975484816 (commit bb8dce3de8), job Quality gates (windows-latest): complexity 12 (limit 10), branch 91.67%. It came from BL-6820.

## Acceptance criteria

- [x] Method split into helpers, each complexity 10 or less, same behaviour.
- [x] A focused test covers the uncovered branch.
- [x] Measure-CodeQuality for Curl.Engine.UnitLibrary passes for QueuedMillisecondsLeft and the helpers.

## Notes

Split QueuedTimeLimit and PositiveOrDefault out of QueuedMillisecondsLeft (complexity 6 now). Three tests cover the uncovered branch (a transfer not yet moved on, a transfer already done, an overall timeout longer than the connect timeout). Measure-CodeQuality for Curl.Engine.UnitLibrary: 0 failing, branch 100.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 14f56208 edad0b82 42f67b22.
- 2026-12-16: Doing -> Done. QueuedMillisecondsLeft split into helpers and fully covered; Engine quality gate passes
