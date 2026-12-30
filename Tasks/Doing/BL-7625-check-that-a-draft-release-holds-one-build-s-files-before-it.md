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
completed:
---
# BL-7625 — Check that a draft release holds one build's files before it is published

## Goal

A draft release that holds another build's files is never made public.

## Context

Found by the second review before `v1.0.1` (2026-12-29) in `Complete-GitHubRelease.ps1` (BL-7624). `Assert-OneBuild` runs before the edit only when a file is missing. A draft that already holds every file of an earlier build is therefore published first, and the job fails after that. The next run then finds a complete public release and pushes its own, different packages to nuget.org.

## Acceptance criteria

- [ ] The check runs before any draft is published; a test with a stand-in `gh` pins the order.
- [ ] When the public release holds other files than this build's, the job stops before the push to nuget.org and says what to do, unless nuget.org already has every package of that version.
- [ ] A first release and "Re-run failed jobs" work as before.
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: ab24fc47 af7fed5d 9fb8aa78 efc6e1b7.
