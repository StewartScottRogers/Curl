---
id: BL-6602
title: Fix quality gate failures in Curl.Protocol.Abstractions (CI run 48353423460)
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/StorageDownloadVerification.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/CurlUrlHostNameMapping.cs]
requirement: none
created: 2026-12-09
completed: 2026-12-09
---
# BL-6602 — Fix quality gate failures in Curl.Protocol.Abstractions (CI run 48353423460)

## Goal

Every member listed below is back inside the four quality gates (100% line and branch coverage, cyclomatic complexity at most 10, CRAP at most 30), so CI's `Quality gates (windows-latest)` job passes.

## Context

CI run 48353423460 (commit `3100eaabaf`) failed `Quality gates (windows-latest)`: `Measure-CodeQuality.ps1` reported these members outside a gate, all from the 2026-12-09 fitness-review fixes:

- `StorageDownloadVerification.CopyAsync (async): line coverage and complexity`
- `CurlUrlHostNameMapping.Map(string, bool): complexity`

The gate measures complexity from the coverage report (stricter than CA1502 for async methods and lambdas). Split a complex method into well-named smaller ones, and cover each missing line or branch with a focused unit test in the library's own `.UnitTests` project; never change `CodeMetricsConfig.txt` and never add `ExcludeFromCodeCoverage` to dodge a gate. A path only reachable off Windows still counts: cover it with a test that reaches it through a seam. Behaviour must not change. Check locally with `powershell -NoProfile -File Measure-CodeQuality.ps1` limited to the affected projects if it supports that, or with the coverage collector on the affected test projects.

## Acceptance criteria

- [x] Each listed member is within all four gates as `Measure-CodeQuality.ps1` measures them.
- [x] No behaviour change: the affected projects' existing fast tests still pass unchanged.
- [x] `dotnet build -warnaserror` is clean and the affected `.UnitTests` projects are green.

## Notes

## Log

- 2026-12-09: Created.
- 2026-12-09: Backlog -> Doing. Criteria at claim: a7be97e7 159c475d d8402f8f.
- 2026-12-09: Doing -> Done. Split Map and CopyAsync into smaller members; build and abstractions fast tests green.
