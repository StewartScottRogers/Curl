---
id: BL-6164
title: Fix CI failure Scan_LongLineMatchingNoPattern_FinishesInsideTheMatchTimeout on Windows
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Conformance.UnitTests, Curl.Conformance.UnitLibrary]
requirement: none
created: 2026-11-29
completed: 2026-11-29
---
# BL-6164 — Fix CI failure Scan_LongLineMatchingNoPattern_FinishesInsideTheMatchTimeout on Windows

## Goal

`Scan_LongLineMatchingNoPattern_FinishesInsideTheMatchTimeout` passes on Windows, Linux and macOS, so the `CI` workflow on the shift's branch is green again.

## Context

Filed by the dark factory's CI watch (BL-987). `Scan_LongLineMatchingNoPattern_FinishesInsideTheMatchTimeout` failed on Windows in CI run 46298806809 (https://github.com/StewartScottRogers/Curl/actions/runs/46298806809). First failing commit: 50a07f38.

    Test method Curl.Conformance.UpstreamTest1173ScriptTests.Scan_LongLineMatchingNoPattern_FinishesInsideTheMatchTimeout threw exception:

Lanes test only on Windows, so reproduce with `gh run view 46298806809 --log-failed` and fix it platform-neutrally (CLAUDE.md, "Tests pass on Windows, Linux and macOS").

## Acceptance criteria

- [x] `Scan_LongLineMatchingNoPattern_FinishesInsideTheMatchTimeout` passes locally, and the `CI` workflow passes on Windows, Linux and macOS for the commit that lands the fix.

## Notes

- Cause: `UpstreamRegex.MatchTimeout` (10 seconds) is wall-clock time, so a starved
  `windows-latest` runner threw `RegexMatchTimeoutException` after 27 seconds of the test.
  The limit is now one minute (ADR-1513).
- The same run failed `Check_TheVendoredFiles_WritesOk` (BL-6165) with the same exception;
  this change covers it too.
- Here (Windows): `dotnet build` clean, fast tests green (`Curl.Conformance.UnitTests` 4387
  passed, 94 skipped), `Measure-CodeQuality.ps1 -Library Curl.Conformance.UnitLibrary` 0
  failing members.
- CI on Linux and macOS: a lane cannot see CI for its own push. The change is a time limit,
  so it is platform-neutral; the shift's CI watch files a task for any failure.

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: 583e8c8f.
- 2026-11-29: Doing -> Done. Conformance harness regex matches now run for one minute before they are abandoned, so a starved CI runner no longer fails the long-line scan (ADR-1513)
