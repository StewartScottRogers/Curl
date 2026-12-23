---
id: BL-7083
title: Say that the file is in use when an smb upload cannot open it
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Smb]
requirement: none
created: 2026-12-22
completed: 2026-12-23
---
# BL-7083 — Say that the file is in use when an smb upload cannot open it

## Goal

An smb upload to a file another client holds open for writing fails with a message that says so.

## Context

Reported by the lane that fixed BL-6990 (ADR-1694), not tested: append uploads now deny other writers, and a file already held open would probably be reported as "Remote file not found".

## Acceptance criteria

- [x] A test pins the exit code and message for a sharing violation, distinct from a missing file.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Commit: `fix(smb): BL-7083`. A sharing violation was reported as Remote file not found; now exit 9, Remote file is in use by another client (ADR-1790). Not tried against a real server.

## Log

- 2026-12-22: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: adf40afb c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51358501764 passed
