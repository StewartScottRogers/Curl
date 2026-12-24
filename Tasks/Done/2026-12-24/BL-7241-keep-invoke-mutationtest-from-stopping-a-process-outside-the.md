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
completed: 2026-12-23
---
# BL-7241 — Keep Invoke-MutationTest from stopping a process outside the tree it is told to stop

## Goal

`Stop-ProcessTree` stops only the run it was given and processes that run started, so the self-test and an audit cannot stop themselves.

## Context

CI run 51445824674 (f083535c2b, 2026-12-23) failed only in `Audit self-tests (windows-latest)`: `Invoke-MutationTest.ps1 -SelfTest exited -1`. Every check it printed passed. The process ended during the check "a kill step that does nothing still ends the run within the grace periods (BL-5593)", before its last three checks. The same job passed in runs 51426569634, 51432050511 and 51437824295 before it and in 51447748256 after it, and no audit file changed.

Likely cause, from reading and not proven: that check is one of the two that use the fallback in `Stop-ProcessTree`, which stops every id `Get-ProcessTreeIds` returns with `Stop-Process -Force`. A process stopped that way ends with -1. The tree is built from `ParentProcessId` alone. Windows keeps the parent's id after the parent has ended and reuses ids, so a new process that is given a dead parent's old id appears to be the parent of that process's children, which can include the self-test itself.

`Audit/` is a guarded path: change it only through the `audit` branch, in an interactive session.

## Acceptance criteria

- [x] `Get-ProcessTreeIds` and `Get-ProcessTreePeakBytes` leave out a process that was started before the process its parent id names.
- [x] `Stop-ProcessTree` never stops the process it runs in or one above it.
- [x] The self-test pins both with made-up process rows, and passes on Windows PowerShell 5.1 and on `pwsh`.
- [x] The change reached `master` through the `audit` branch on green CI.

## Notes

- 2026-12-23: Fixed in 1c8113cb6f, merged to `master` as pull request 518 (merge 004575e4c5) on green CI run 51466678093, whose self-test job uses Windows PowerShell 5.1 on Windows and `pwsh` on Linux. Run again on one Windows computer: exit 0 on `pwsh`, and exit 0 with 51 passes on 5.1. Two self-tests run at the same time can fail the BL-4827 check, because each looks for the other's identical command line; run one at a time.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 5b2c74c6 29f28cf8 0489998e a87ea264.
- 2026-12-23: Doing -> Done. Merged to master as pull request 518 (1c8113cb6f) on green CI run 51466678093; self-test passes on Windows PowerShell 5.1 and pwsh.
