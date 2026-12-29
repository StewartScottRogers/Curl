---
id: BL-7574
title: Fix AF-1100: BL-7389 was claimed 5 times and sent back from Doing to Backlog 4 times before it was Done
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Tasks/Done/2026-12-28/BL-7389-word-a-reset-under-k-as-curl-does-on-windows-when-the-server.md]
lane: no
requirement: none
created: 2026-12-28
completed:
---
# BL-7574 — Fix AF-1100: BL-7389 was claimed 5 times and sent back from Doing to Backlog 4 times before it was Done

## Goal

The cause of the factory behaviour the audit office reported as AF-1100 is fixed: the finding's measurement, run over the logs written after the fix, gives its expected result, so a re-audit of that window can close the finding.

## Context

Filed from audit finding AF-1100 (Low, process auditor), which Stewart accepted. The finding is `Audit/Findings/AF-1100-bl-7389-was-claimed-5-times-and-sent-back-from-doi.md`.

Location: `Tasks/Done/2026-12-28/BL-7389-word-a-reset-under-k-as-curl-does-on-windows-when-the-server.md`

Location: `Tasks/Done/2026-12-28/BL-7389-word-a-reset-under-k-as-curl-does-on-windows-when-the-server.md`

Log: claimed 2026-12-25, 12-26, 12-27, 12-27 and 12-28; Doing -> Backlog on 12-26 (twice), 12-27 (twice). The code fix for the goal (8b27a9990b) was pushed in the first run. The later runs chased criterion 2, which required every client-certificate refusal case to match curl, including differences the 12-26 notes measured as older than the fix. The fourth return says 'No code change in this run' and that a certificate measurement harness was needed. Criterion 2 was finally ticked by the coordinating session with one case unmeasurable. Cause: a broad criterion on a narrow task, not split into its own task after the first return. Share of lane time cannot be measured (no lane logs).

Reproduction, from the finding:

Run from the repository root:

```powershell
Select-String -Path Tasks/Done/2026-12-28/BL-7389-*.md -Pattern 'Backlog -> Doing|Doing -> Backlog'
```

- Expected: At most 2 claims and fewer than 2 returns to Backlog.
- Actual: 5 'Backlog -> Doing' lines and 4 'Doing -> Backlog' lines.

The reproduction measures a frozen copy of the logs, which no fix can change, so this task's evidence is the same measurement run over the live logs written after the fix landed (ADR-0761). The finding closes only when a later re-audit by the process auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [ ] The finding's measurement, run over the live logs written after the fix landed (`-LogRoot` the repository's `.logs` folder, `-CiRunsJson` a fresh `gh run list --workflow CI --branch work/dark-factory --json databaseId,status,conclusion,headSha,createdAt,updatedAt --limit 500`, counting only trace lines and CI runs from the fix's landing time), gives the finding's expected result; Notes name the fix, its landing time, the window and the numbers. If no factory shift has run since the fix, the task waits in Backlog.
- [ ] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

## Log

- 2026-12-28: Created.
