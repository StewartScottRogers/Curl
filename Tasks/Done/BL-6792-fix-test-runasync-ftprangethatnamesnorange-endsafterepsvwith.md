---
id: BL-6792
title: Fix test RunAsync_FtpRangeThatNamesNoRange_EndsAfterEpsvWithExit0 to curl 8.24.0's exit 33
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Hosts/Curl/Curl.Console.UnitTests/CurlCommandRunnerRangeTextHandOffTests.cs]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6792 — Fix test RunAsync_FtpRangeThatNamesNoRange_EndsAfterEpsvWithExit0 to curl 8.24.0's exit 33

## Goal

<!-- One sentence: the observable outcome once this task is done. -->

## Context

<!-- Why this matters, and where to start: requirement IDs, ADRs, projects, files, upstream curl links with the curl version. -->

## Acceptance criteria

- [x] <!-- A statement someone else can check from the repository without asking a question. -->

## Notes

The Console test pinned curl 8.21.0's exit 0 for an FTP -r text naming no range; renamed to ...EndsAfterEpsvWithExit33 and asserts exit 33, EPSV sent, no RETR (BL-6771 behaviour). Console fast tests: 3777 passed, 0 failed, 45 skipped.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: fbecace0.
- 2026-12-16: Doing -> Done. Test renamed and updated to curl 8.24.0 exit 33
