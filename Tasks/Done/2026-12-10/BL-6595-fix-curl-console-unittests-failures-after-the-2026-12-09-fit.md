---
id: BL-6595
title: Fix Curl.Console.UnitTests failures after the 2026-12-09 fitness fixes
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Conformance/Harness/Curl.Conformance.UnitTests/UpstreamConformanceTests.cs, Hosts/Curl/Curl.Console.UnitTests/CurlCompositionRtspTests.cs, Hosts/Curl/Curl.Console.UnitTests/DeferredOutputFileStreamTests.cs]
requirement: none
created: 2026-12-09
completed: 2026-12-09
---
# BL-6595 — Fix Curl.Console.UnitTests failures after the 2026-12-09 fitness fixes

## Goal

Curl.Console.UnitTests and the conformance ratchet are green on Windows again.

## Context

Tests pinned behaviour that BL-6555/ADR-1569 (RTSP body), BL-6568/ADR-1574 (Windows raw-byte -J names) and BL-6553/ADR-1570 (Windows IDNA transitional) changed on purpose.

## Acceptance criteria

- [x] Curl.Console.UnitTests, Rtsp and Conformance harness fast tests pass.

## Notes

Causes, all tests pinning old behaviour: RTSP body on stdout (test updated, renamed); conin tests use raw-byte stream path; test165 not held on Windows. Not verified on Linux/macOS.

## Log

- 2026-12-09: Created.
- 2026-12-09: Backlog -> Doing. Criteria at claim: 14f3fb34.
- 2026-12-09: Doing -> Done. Updated three tests pinning behaviour changed on purpose
