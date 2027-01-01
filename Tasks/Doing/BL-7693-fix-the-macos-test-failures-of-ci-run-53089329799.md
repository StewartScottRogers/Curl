---
id: BL-7693
title: Fix the macOS test failures of CI run 53089329799
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitTests, Transfer/Networking/Curl.Networking.UnitLibrary, Transfer/Core, Extended/Features/Dane, Conformance/Extended]
requirement: none
created: 2026-12-31
completed:
---
# BL-7693 — Fix the macOS test failures of CI run 53089329799

## Goal

CI passes on macOS again, now that SKIP_MACOS_TESTS is deleted.

## Context

CI run 53089329799 (commit 44eb8e5844), job Build and test (macos-latest): 17 fast tests failed, 12 in Curl.Networking.UnitTests, 3 in Curl.Extension.Dane.UnitTests,
1 in Curl.Core.UnitTests and 1 in Curl.Conformance.Extended.UnitTests. The Curl Software Engineer session works on it.

## Acceptance criteria

- [ ] A CI run on work/dark-factory passes Build and test (macos-latest), (ubuntu-latest) and (windows-latest).

## Notes

## Log

- 2026-12-31: Created.
- 2026-12-31: Backlog -> Doing. Criteria at claim: d3a5ce80.
