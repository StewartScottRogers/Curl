---
id: BL-7136
title: Upper-case the percent escapes of a command-line URL path as curl 8.24.0 does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console.UnitTests/CurlCommandRunnerUrlPathEscapeTests.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7136 — Upper-case the percent escapes of a command-line URL path as curl 8.24.0 does

## Goal

A URL typed as `/%7ea?%3d` is requested with the request line curl 8.24.0 sends.

## Context

Found during BL-7046. Measured, Windows: curl 8.24.0 sends `GET /%7Ea?%3d` (path escapes upper-cased, query left alone). The port's request line for a typed URL was not measured.

## Acceptance criteria

- [x] A test pins the request line for `/%7ea?%3d` typed on the command line to `GET /%7Ea?%3d`, as re-measured from curl 8.24.0.

## Notes

Already fixed before this task: `HttpUrlText.OriginTarget` upper-cases the path (ADR-0911, CGR-054). Re-measured 2026-12-23 with curl 8.24.0 (Windows): direct `GET /%7Ea?%3d`, through `-x` `GET http://h.example/%7ea?%3d`; Curl built from this branch sent the same direct line. No product change; `CurlCommandRunnerUrlPathEscapeTests` pins both. `ipfs://` paths (BL-7115) go through the same HTTP handler, so they stay consistent.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 9db44eb7.
- 2026-12-23: Doing -> Done. CI run 51298191849 passed on Windows, Linux and quality; macOS tests are skipped
