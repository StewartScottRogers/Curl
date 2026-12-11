---
id: BL-6721
title: Fix CI failure CreateRunner_VerboseIncludeWithBody RTSP connection line after BL-6713
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console.UnitTests/CurlCompositionRtspTests.cs]
requirement: none
created: 2026-12-11
completed: 2026-12-11
---
# BL-6721 — Fix CI failure CreateRunner_VerboseIncludeWithBody RTSP connection line after BL-6713

## Goal

The Console RTSP test expects curl 8.23.0's "left intact" line after a successful reply with a body.

## Context

BL-6713 (STD-466, measured against curl 8.23.0) keeps the connection after a successful reply with a body; the test still pinned the 8.18 "shutting down connection" line. The test covers the same case as STD-466, so the test was stale, not the product.

## Acceptance criteria

- [x] The test is renamed ...LeavesTheConnectionIntact, expects the left intact line, and Curl.Console.UnitTests RTSP tests pass.

## Notes

## Log

- 2026-12-11: Created.
- 2026-12-11: Backlog -> Doing. Criteria at claim: 09656a55.
- 2026-12-11: Doing -> Done. Test updated to curl 8.23.0 behaviour (STD-466); Console RTSP tests pass
