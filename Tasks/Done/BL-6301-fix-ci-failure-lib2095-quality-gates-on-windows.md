---
id: BL-6301
title: Fix CI failure Lib2095 quality gates on Windows
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Conformance.LibTest.UnitLibrary/Lib2095.cs, Curl.Conformance.LibTest.UnitTests/Lib2095Tests.cs]
requirement: none
created: 2026-12-03
completed: 2026-12-03
---
# BL-6301 — Fix CI failure Lib2095 quality gates on Windows

## Goal

<!-- One sentence: the observable outcome once this task is done. -->

## Context

<!-- Why this matters, and where to start: requirement IDs, ADRs, projects, files, upstream curl links with the curl version. -->

## Acceptance criteria

- [x] <!-- A statement someone else can check from the repository without asking a question. -->

## Notes

## Log

- 2026-12-03: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: fbecace0.
- 2026-12-03: Doing -> Done. Split TransferWithBlobsAsync, LoadFile catches SystemException; library 0 failing members
