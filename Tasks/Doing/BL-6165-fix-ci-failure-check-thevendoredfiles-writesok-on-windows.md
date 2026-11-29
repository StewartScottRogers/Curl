---
id: BL-6165
title: Fix CI failure Check_TheVendoredFiles_WritesOk on Windows
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Conformance.UnitTests, Curl.Conformance.UnitLibrary]
requirement: none
created: 2026-11-29
completed:
---
# BL-6165 — Fix CI failure Check_TheVendoredFiles_WritesOk on Windows

## Goal

`Check_TheVendoredFiles_WritesOk` passes on Windows, Linux and macOS, so the `CI` workflow on the shift's branch is green again.

## Context

Filed by the dark factory's CI watch (BL-987). `Check_TheVendoredFiles_WritesOk` failed on Windows in CI run 46298806809 (https://github.com/StewartScottRogers/Curl/actions/runs/46298806809). First failing commit: 50a07f38.

    Test method Curl.Conformance.UpstreamTest1275ScriptTests.Check_TheVendoredFiles_WritesOk threw exception:

Lanes test only on Windows, so reproduce with `gh run view 46298806809 --log-failed` and fix it platform-neutrally (CLAUDE.md, "Tests pass on Windows, Linux and macOS").

## Acceptance criteria

- [ ] `Check_TheVendoredFiles_WritesOk` passes locally, and the `CI` workflow passes on Windows, Linux and macOS for the commit that lands the fix.

## Notes

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: ab2c3d61.
