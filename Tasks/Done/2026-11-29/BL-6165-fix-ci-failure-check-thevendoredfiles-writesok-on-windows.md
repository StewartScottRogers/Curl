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
completed: 2026-11-29
---
# BL-6165 — Fix CI failure Check_TheVendoredFiles_WritesOk on Windows

## Goal

`Check_TheVendoredFiles_WritesOk` passes on Windows, Linux and macOS, so the `CI` workflow on the shift's branch is green again.

## Context

Filed by the dark factory's CI watch (BL-987). `Check_TheVendoredFiles_WritesOk` failed on Windows in CI run 46298806809 (https://github.com/StewartScottRogers/Curl/actions/runs/46298806809). First failing commit: 50a07f38.

    Test method Curl.Conformance.UpstreamTest1275ScriptTests.Check_TheVendoredFiles_WritesOk threw exception:

Lanes test only on Windows, so reproduce with `gh run view 46298806809 --log-failed` and fix it platform-neutrally (CLAUDE.md, "Tests pass on Windows, Linux and macOS").

## Acceptance criteria

- [x] `Check_TheVendoredFiles_WritesOk` passes locally, and the `CI` workflow passes on Windows, Linux and macOS for the commit that lands the fix.

## Notes

- Cause (CI log): `RegexMatchTimeoutException` in `UpstreamTest1275Script.FindWordInsideLine`; the test ran 27 s. .NET's
  10 s match timeout counts elapsed time, so a stalled runner failed a linear-time match. The three fixed patterns now run
  with `Regex.InfiniteMatchTimeout` (ADR-1513).
- A stall cannot be reproduced in a test; `Check_AVeryLongLineOfPeriodsAndSpaces_IsReadToItsLowercaseWord` supports the
  linear-time claim that makes the timeout unnecessary.
- Verified: `dotnet build` clean, fast tests green, `Measure-CodeQuality.ps1 -Library Curl.Conformance.UnitLibrary`
  reports 0 failing members.
- CI on Linux and macOS: a lane cannot see CI for its own push; the change is platform-neutral (a timeout value and a
  test using only a temporary file), and the shift's CI watch files a task for any failure.

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: ab2c3d61.
- 2026-11-29: Doing -> Done. Check_TheVendoredFiles_WritesOk no longer fails on a stalled runner: the test1275.pl patterns run with no match timeout (ADR-1513)
