---
id: BL-7136
title: Upper-case the percent escapes of a command-line URL path as curl 8.24.0 does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/CurlUrlParser.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7136 — Upper-case the percent escapes of a command-line URL path as curl 8.24.0 does

## Goal

A URL typed as `/%7ea?%3d` is requested with the request line curl 8.24.0 sends.

## Context

Found during BL-7046. Measured, Windows: curl 8.24.0 sends `GET /%7Ea?%3d` (path escapes upper-cased, query left alone). The port's request line for a typed URL was not measured.

## Acceptance criteria

- [ ] A test pins the request line for `/%7ea?%3d` typed on the command line to `GET /%7Ea?%3d`, as re-measured from curl 8.24.0.

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 9db44eb7.
