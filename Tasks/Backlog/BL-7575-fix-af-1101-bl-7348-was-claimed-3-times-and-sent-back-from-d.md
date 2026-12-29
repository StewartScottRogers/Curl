---
id: BL-7575
title: Fix AF-1101: BL-7348 was claimed 3 times and sent back from Doing to Backlog twice
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Tasks/Done/2026-12-26/BL-7348-find-why-the-silent-server-socket-action-test-fails-on-a-bus.md]
lane: no
requirement: none
created: 2026-12-28
completed:
---
# BL-7575 — Fix AF-1101: BL-7348 was claimed 3 times and sent back from Doing to Backlog twice

## Goal

The cause of the factory behaviour the audit office reported as AF-1101 is fixed: the finding's measurement, run over the logs written after the fix, gives its expected result, so a re-audit of that window can close the finding.

## Context

Filed from audit finding AF-1101 (Low, process auditor), which Stewart accepted. The finding is `Audit/Findings/AF-1101-bl-7348-was-claimed-3-times-and-sent-back-from-doi.md`.

Location: `Tasks/Done/2026-12-26/BL-7348-find-why-the-silent-server-socket-action-test-fails-on-a-bus.md`

Location: `Tasks/Done/2026-12-26/BL-7348-find-why-the-silent-server-socket-action-test-fails-on-a-bus.md`

Log: claimed 2026-12-24, put back the same day 'for an urgent CI fix (WaitForHostWithinMaxTimeAsync coverage)'; claimed 12-25, put back because 'the coordinator widened its criteria while it was claimed; claiming it again with them'; claimed again 12-25, Done. One return was a CI-fix preemption, the other a criteria edit on a live claim.

Reproduction, from the finding:

Run from the repository root:

```powershell
Select-String -Path Tasks/Done/2026-12-26/BL-7348-*.md -Pattern 'Backlog -> Doing|Doing -> Backlog'
```

- Expected: At most 2 claims and fewer than 2 returns to Backlog.
- Actual: 3 'Backlog -> Doing' lines and 2 'Doing -> Backlog' lines.

The reproduction measures a frozen copy of the logs, which no fix can change, so this task's evidence is the same measurement run over the live logs written after the fix landed (ADR-0761). The finding closes only when a later re-audit by the process auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [ ] The finding's measurement, run over the live logs written after the fix landed (`-LogRoot` the repository's `.logs` folder, `-CiRunsJson` a fresh `gh run list --workflow CI --branch work/dark-factory --json databaseId,status,conclusion,headSha,createdAt,updatedAt --limit 500`, counting only trace lines and CI runs from the fix's landing time), gives the finding's expected result; Notes name the fix, its landing time, the window and the numbers. If no factory shift has run since the fix, the task waits in Backlog.
- [ ] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

## Log

- 2026-12-28: Created.
