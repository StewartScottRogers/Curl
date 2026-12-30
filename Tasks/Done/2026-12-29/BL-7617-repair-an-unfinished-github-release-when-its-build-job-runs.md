---
id: BL-7617
title: Repair an unfinished GitHub release when its build job runs again
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [.github/workflows/release.yml]
requirement: none
created: 2026-12-29
completed: 2026-12-29
---
# BL-7617 — Repair an unfinished GitHub release when its build job runs again

## Goal

A repeated release job never pushes packages to nuget.org while the GitHub release is a draft or lacks files.

## Context

Found by the shift-end review of 2026-12-29 (`347077159a..e70289edee`) by reading the code; not reproduced yet. When the job ends during `gh release create`, a draft can stay behind. The repeat finds it with `gh release view`, prints that it exists already and goes on to nuget.org (`release.yml:625`), so `releases/latest` lacks the version. That `gh release view` gives drafts is not tested.

## Acceptance criteria

- [x] The step checks that an existing release is public and has every file of `dist` with the same size; otherwise it uploads what is missing and publishes it, or fails before nuget.org.
- [x] The step's logic is tested with a made-up release list, without touching a real release.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- The logic is `.github/release/Complete-GitHubRelease.ps1`, run after the release is created or found. `Test-CompleteGitHubRelease.ps1` tests it with a stand-in `gh`, and the describe job runs that test.
- The release job now checks out `.github/release`, before the download so that `dist` stays.
- Not tested: that the real `gh release view` and `gh release upload` work on a draft, and the job itself.
- A draft of an older release, repaired after a newer one was published, would be marked latest, as its creation would have.
- No library changed, so `Measure-CodeQuality.ps1` was not run.

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: b3fac55e 2a80045b c271975f efc6e1b7.
- 2026-12-29: Doing -> Done. CI run 52610829716 passed
