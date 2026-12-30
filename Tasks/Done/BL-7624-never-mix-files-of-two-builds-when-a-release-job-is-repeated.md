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
completed: 2026-12-29
---
# BL-7624 — Never mix files of two builds when a release job is repeated in full

## Goal

A repeated release job leaves a public, complete release exactly as it is.

## Context

Found by the review before `v1.0.1` (2026-12-29) in `Complete-GitHubRelease.ps1` (BL-7617). "Re-run all jobs" on a released tag builds the files again. `Get-LackingFile` compares name, size and state, so an archive whose size changed replaces the public one, while `SHA256SUMS`, which always has the same length, stays. The sums are then wrong. "Re-run failed jobs" and a first release are not affected.

## Acceptance criteria

- [x] A public release with every file present and fully uploaded is never changed, whatever the sizes of a new build's files; a test with a stand-in `gh` pins it.
- [x] A release that lacks files, or holds half-uploaded ones, is never completed with files of another build: either all files come from one build, or the job fails and says what to do.
- [x] A first release, and "Re-run failed jobs", work as before.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

- A public release holding every file name, each fully uploaded, is left alone without comparing bytes.
- An unfinished one is completed only when every file it holds has the SHA-256 (`digest` of `gh release view --json assets`) of the file in `dist`; otherwise the job fails before any upload and names the way out. An asset with no digest counts as another build's.
- "Re-run failed jobs" downloads the same artifacts, so the digests match.
- Tested with a stand-in `gh` only (12 cases). Every asset of `v1.0.0` has a digest (read with `gh release view`).
- After "Re-run all jobs" on a complete release, the job still goes on to push the new build's packages to nuget.org with `--skip-duplicate`: packages already there are skipped.
- No library changed, so `Measure-CodeQuality.ps1` was not run.

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: f9caafc3 7b43cc67 4e48c4ff c271975f efc6e1b7.
- 2026-12-29: Doing -> Done. CI run 52643915253 passed
