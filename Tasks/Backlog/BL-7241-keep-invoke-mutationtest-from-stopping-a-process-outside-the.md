---
id: BL-7241
title: Keep Invoke-MutationTest from stopping a process outside the tree it is told to stop
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Audit/Tools/Invoke-MutationTest.ps1]
requirement: none
created: 2026-12-23
completed:
---
# BL-7241 — Keep Invoke-MutationTest from stopping a process outside the tree it is told to stop

## Goal

`Stop-ProcessTree` stops only the run it was given and processes that run started, so the self-test and an audit cannot stop themselves.

## Context

CI run 51445824674 (f083535c2b, 2026-12-23) failed only in `Audit self-tests (windows-latest)`: `Invoke-MutationTest.ps1 -SelfTest exited -1`. Every check it printed passed. The process ended during the check "a kill step that does nothing still ends the run within the grace periods (BL-5593)", before its last three checks. The same job passed in runs 51426569634, 51432050511 and 51437824295 before it and in 51447748256 after it, and no audit file changed.

Likely cause, from reading and not proven: that check is one of the two that use the fallback in `Stop-ProcessTree`, which stops every id `Get-ProcessTreeIds` returns with `Stop-Process -Force`. A process stopped that way ends with -1. The tree is built from `ParentProcessId` alone. Windows keeps the parent's id after the parent has ended and reuses ids, so a new process that is given a dead parent's old id appears to be the parent of that process's children, which can include the self-test itself.

`Audit/` is a guarded path: change it only through the `audit` branch, in an interactive session.

## Acceptance criteria

- [ ] `Get-ProcessTreeIds` and `Get-ProcessTreePeakBytes` leave out a process that was started before the process its parent id names.
- [ ] `Stop-ProcessTree` never stops the process it runs in or one above it.
- [ ] The self-test pins both with made-up process rows, and passes on Windows PowerShell 5.1 and on `pwsh`.
- [ ] The change reached `master` through the `audit` branch on green CI.

## Notes

## Log

- 2026-12-23: Created.
