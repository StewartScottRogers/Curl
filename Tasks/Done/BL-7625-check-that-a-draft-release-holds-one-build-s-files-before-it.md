---
id: BL-7625
title: Check that a draft release holds one build's files before it is published
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [.github/release]
requirement: none
created: 2026-12-29
completed: 2026-12-29
---
# BL-7625 — Check that a draft release holds one build's files before it is published

## Goal

A draft release that holds another build's files is never made public.

## Context

Found by the second review before `v1.0.1` (2026-12-29) in `Complete-GitHubRelease.ps1` (BL-7624). `Assert-OneBuild` runs before the edit only when a file is missing. A draft that already holds every file of an earlier build is therefore published first, and the job fails after that. The next run then finds a complete public release and pushes its own, different packages to nuget.org.

## Acceptance criteria

- [x] The check runs before any draft is published; a test with a stand-in `gh` pins the order.
- [x] When the public release holds other files than this build's, the job stops before the push to nuget.org and says what to do, unless nuget.org already has every package of that version.
- [x] A first release and "Re-run failed jobs" work as before.
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

`Complete-GitHubRelease.ps1` checks a draft (other bytes, or a file this build lacks) before any upload or publish. A
public, complete release of another build is accepted only when nuget.org lists the tag's version of all of this
build's `.nupkg` files (flat container index; no answer counts as not listed). `Test-CompleteGitHubRelease.ps1` passes
its 15 cases with stand-in `gh` and `Invoke-RestMethod`; no release, tag or package was touched. Criterion 4 is left
unticked: only a script changed, so no local solution build or test ran; CI on the pushed commit runs them.
Cosmetic leftover: after "Re-run all jobs" the two `.snupkg` are still offered with `--skip-duplicate`.
The only caller is the release job in `release.yml`, unchanged.

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: ab24fc47 af7fed5d 9fb8aa78 efc6e1b7.
- 2026-12-29: Doing -> Done. CI run 52653622483 passed
