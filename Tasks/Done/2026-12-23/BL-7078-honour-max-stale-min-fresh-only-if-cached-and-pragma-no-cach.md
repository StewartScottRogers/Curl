---
id: BL-7078
title: Honour max-stale, min-fresh, only-if-cached and Pragma: no-cache in --cache-dir requests
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitLibrary, Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitTests, Documentation/Planning/Decisions]
requirement: none
created: 2026-12-22
completed: 2026-12-22
---
# BL-7078 — Honour max-stale, min-fresh, only-if-cached and Pragma: no-cache in --cache-dir requests

## Goal

A request's own cache directives have the effect RFC 9111 gives them under `--cache-dir`.

## Context

Left over from BL-6985 (ADR-1683), which made a request `max-age` count. These four appear to be ignored; read from the code, not tested.

## Acceptance criteria

- [x] A test pins each directive's effect, including 504 (or a stated refusal) for `only-if-cached` with nothing stored.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Confirmed by tests that failed before the fix (11 of 21): all four directives were ignored. Fixed by `RequestedReuse` (ADR-1763):
`only-if-cached` with nothing reusable is a 504 (exit 22 under -f); `Pragma: no-cache` counts only with no Cache-Control field.
Verified on Windows: HttpCache.UnitTests 241 passed, 1 skipped; Conformance.Extended.UnitTests 1751 passed, 1 skipped; no failing member.

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 3cb3b430 c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51253904162 passed on Windows, Linux and quality; macOS tests are skipped
