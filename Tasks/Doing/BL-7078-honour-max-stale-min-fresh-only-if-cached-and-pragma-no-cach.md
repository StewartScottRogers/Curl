---
id: BL-7078
title: Honour max-stale, min-fresh, only-if-cached and Pragma: no-cache in --cache-dir requests
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitLibrary/CacheValidation.cs]
requirement: none
created: 2026-12-22
completed:
---
# BL-7078 — Honour max-stale, min-fresh, only-if-cached and Pragma: no-cache in --cache-dir requests

## Goal

A request's own cache directives have the effect RFC 9111 gives them under `--cache-dir`.

## Context

Left over from BL-6985 (ADR-1683), which made a request `max-age` count. These four appear to be ignored; read from the code, not tested.

## Acceptance criteria

- [ ] A test pins each directive's effect, including 504 (or a stated refusal) for `only-if-cached` with nothing stored.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 3cb3b430 c271975f efc6e1b7.
