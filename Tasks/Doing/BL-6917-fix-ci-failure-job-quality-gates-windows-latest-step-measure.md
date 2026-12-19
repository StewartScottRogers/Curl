---
id: BL-6917
title: Fix CI failure job Quality gates (windows-latest) step Measure coverage, complexity and CRAP: MultipartFormBodyBuilder.OpenFailure complexity 14
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Core/Curl.Core.UnitLibrary/Multipart/MultipartFormBodyBuilder.cs]
requirement: none
created: 2026-12-18
completed:
---
# BL-6917 — Fix CI failure job Quality gates (windows-latest) step Measure coverage, complexity and CRAP: MultipartFormBodyBuilder.OpenFailure complexity 14

## Goal

CI's quality gate passes again: `MultipartFormBodyBuilder.OpenFailure` is split so every member is within cyclomatic complexity 10.

## Context

CI run 50422462203 on work/dark-factory failed at "Measure coverage, complexity and CRAP": `OpenFailure` (MultipartFormBodyBuilder.cs) has complexity 14 as measured from the coverage report (stricter than CA1502). It came from BL-6882 (commit 02e0bf9e87), whose lane skipped the full gate.

## Acceptance criteria

- [ ] `OpenFailure` and every member it is split into are within the gates (complexity at most 10, CRAP at most 30, 100% line and branch coverage).
- [ ] Behaviour is unchanged and all Curl.Core.UnitTests fast tests are green.
- [ ] `Measure-CodeQuality.ps1 -Library Curl.Core.UnitLibrary` reports 0 failing members.

## Notes

## Log

- 2026-12-18: Created.
- 2026-12-18: Backlog -> Doing. Criteria at claim: 25472b09 20521802 3cf3cecb.
