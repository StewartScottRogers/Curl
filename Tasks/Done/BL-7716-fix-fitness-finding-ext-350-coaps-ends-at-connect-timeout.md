---
id: BL-7716
title: Fix fitness finding EXT-350: coaps ends at --connect-timeout
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Extended/Protocols/Coap]
requirement: none
created: 2027-01-01
completed: 2027-01-01
---
# BL-7716 — Fix fitness finding EXT-350: coaps ends at --connect-timeout

## Goal

A coaps handshake that gets no answer ends at --connect-timeout.

## Context

Surly DockerServerTests/reports/Curl-Fitness-Review-2027-01-01T0811.md (commit c5ee4330f), reviewing v1.0.2, Windows only; it gives the repro and acceptance check. Read it with gh api repos/StewartScottRogers/Surly/contents/<path>.

## Acceptance criteria

- [x] A focused unit test fails without the fix and passes with it.
- [x] The finding's acceptance check in the report is met.

## Notes

Commit dc8a0bb415, ADR-2055. Cause: the handler never read `ConnectTimeout`. `CoapConnectLimit` holds the lookup and the handshake to it, 300 seconds by default. Measured on Windows with a silent UDP port: the finding's repro is exit 28 with `time_total` 2.09. `CoapsConnectTimeoutTests`, which hang until the run is aborted with the fix switched off.

GitHub run 53202877275 on the same code: tests passed on Windows, Linux and macOS and all four gates passed; its macOS audit self-tests and Curl.Mcp pack were still queued.

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 0fa67024 d3edcb24.
- 2027-01-01: Doing -> Done. CI run 53230970622 passed
