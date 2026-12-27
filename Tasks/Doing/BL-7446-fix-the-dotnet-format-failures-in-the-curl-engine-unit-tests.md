---
id: BL-7446
title: Fix the dotnet format failures in the Curl.Engine unit tests
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitTests]
requirement: none
created: 2026-12-27
completed:
---
# BL-7446 — Fix the dotnet format failures in the Curl.Engine unit tests

## Goal

`dotnet format --verify-no-changes` passes on `Curl.Engine.UnitTests`.

## Context

Found by session lane 1 on 2026-12-27 during BL-7437: 7 errors in files that task did not change, for example `Std418Tests.cs:33` and the import order in `ScpUploadThroughCurlApiTests.cs`. They hide a format error of a new change. BL-7405 did the same for other test projects.

## Acceptance criteria

- [ ] `dotnet format Transfer/Engine/Curl.Engine.UnitTests --verify-no-changes` passes.
- [ ] Only layout and import order change, and the Engine tests pass.

## Notes

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 7e28de95 c3b033a9.
