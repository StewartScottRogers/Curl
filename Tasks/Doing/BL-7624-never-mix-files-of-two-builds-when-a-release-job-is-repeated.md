---
id: BL-7624
title: Never mix files of two builds when a release job is repeated in full
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [.github/release]
requirement: none
created: 2026-12-29
completed:
---
# BL-7624 — Never mix files of two builds when a release job is repeated in full

## Goal

A repeated release job leaves a public, complete release exactly as it is.

## Context

Found by the review before `v1.0.1` (2026-12-29) in `Complete-GitHubRelease.ps1` (BL-7617). "Re-run all jobs" on a released tag builds the files again. `Get-LackingFile` compares name, size and state, so an archive whose size changed replaces the public one, while `SHA256SUMS`, which always has the same length, stays. The sums are then wrong. "Re-run failed jobs" and a first release are not affected.

## Acceptance criteria

- [ ] A public release with every file present and fully uploaded is never changed, whatever the sizes of a new build's files; a test with a stand-in `gh` pins it.
- [ ] A release that lacks files, or holds half-uploaded ones, is never completed with files of another build: either all files come from one build, or the job fails and says what to do.
- [ ] A first release, and "Re-run failed jobs", work as before.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: f9caafc3 7b43cc67 4e48c4ff c271975f efc6e1b7.
