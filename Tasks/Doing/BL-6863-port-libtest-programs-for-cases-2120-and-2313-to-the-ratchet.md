---
id: BL-6863
title: Port libtest programs for cases 2120 and 2313 to the ratchet
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib2120.cs, Conformance/LibTest/Curl.Conformance.LibTest.UnitTests/Lib2120Tests.cs]
requirement: none
created: 2026-12-17
completed:
---
# BL-6863 — Port libtest programs for cases 2120 and 2313 to the ratchet

## Goal

Upstream cases 2120 and 2313 run in the conformance harness and pass.

## Context

Gap run 2026-12-17_1320 lists 2120 and 2313 as harness-unsupported: lib2120.c (receive pause with a chunked body, curl 8.24.0) and lib2313.c (websocket PONG queued while the send buffer is blocked) have no libtest port.

## Acceptance criteria

- [ ] Case 2120 passes in the ratchet and is listed in PassingUpstreamCases.txt.
- [ ] Case 2313 passes in the ratchet, or Notes says why it cannot run in the harness.
- [ ] Measure-CodeQuality reports no member outside the four gates for the changed libraries, dotnet build is clean and the fast tests are green.

## Notes

## Log

- 2026-12-17: Created.
- 2026-12-17: Backlog -> Doing. Criteria at claim: fbecace0.
- 2026-12-17: Doing -> Backlog. criteria written after first claim
- 2026-12-17: Backlog -> Doing. Criteria at claim: 5fadf2b2 e763ca2a 2ea827c4.
