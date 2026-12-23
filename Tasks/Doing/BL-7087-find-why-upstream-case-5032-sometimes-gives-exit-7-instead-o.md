---
id: BL-7087
title: Find why upstream case 5032 sometimes gives exit 7 instead of 28
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Conformance/Harness/Curl.Conformance.UnitTests]
requirement: none
created: 2026-12-22
completed:
---
# BL-7087 — Find why upstream case 5032 sometimes gives exit 7 instead of 28

## Goal

Upstream case 5032 gives exit 28 on every run on Windows.

## Context

Seen by the lane on BL-7071 (2026-12-22): in 3 of 11 full runs of `Curl.Conformance.UnitTests` on Windows, both attempts gave exit 7. The cause is unknown; the machine was loaded on purpose in some of those runs. That lane also reports that the fix of BL-6294 (thread-pool starvation) stops helping under high memory load, so check that first.

## Acceptance criteria

- [ ] The cause is named in Notes, with how it was reproduced.
- [ ] The case passes in 20 full runs in a row on Windows.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 7e8e7dbf 24812316 c271975f efc6e1b7.
