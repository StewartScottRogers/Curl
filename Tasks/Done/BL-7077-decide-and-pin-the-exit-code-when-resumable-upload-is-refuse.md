---
id: BL-7077
title: Decide and pin the exit code when --resumable-upload is refused at creation
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/ResumableUpload/Curl.Extension.ResumableUpload.UnitLibrary, Extended/Features/ResumableUpload/Curl.Extension.ResumableUpload.UnitTests, Documentation/Planning/Decisions]
requirement: none
created: 2026-12-22
completed: 2026-12-22
---
# BL-7077 — Decide and pin the exit code when --resumable-upload is refused at creation

## Goal

A `--resumable-upload` whose creation request is refused does not look like success to a script.

## Context

Left over from BL-6986 (ADR-1685), which made a refused append or HEAD exit 22 with or without `-f`. A refused creation (403, for example) still exits 0 without `-f`, although nothing was uploaded. Decide whether it should follow ADR-1685 and record why.

## Acceptance criteria

- [x] A test pins the exit code for a 403, 413 and 500 creation, with and without `-f`, and ADR-1685 or its successor states the rule.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

A creation not answered 2xx was returned as the transfer's success without `-f`; it now ends with exit 22
(ADR-1743, amending ADR-1685). Commit `fix(resumable-upload): BL-7077`.

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 0b3f5b22 c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51243180663 passed on Windows, Linux and quality; macOS tests are skipped
