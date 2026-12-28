---
id: BL-7369
title: Send a curl-proto helper's standard error where --stderr points
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Extended/Protocols/Plugin]
requirement: none
created: 2026-12-24
completed: 2026-12-28
---
# BL-7369 — Send a curl-proto helper's standard error where --stderr points

## Goal

With `--stderr`, what a `curl-proto-<scheme>` helper writes to its standard error goes where `--stderr` points.

## Context

Found doing BL-7351, which did this for MCP stdio servers (ADR-1936) through `ProtocolHandlerServices.RedirectedStandardError` and `IExtensionProcessStarter.StartWithStandardErrorPiped`. The plugin helper is still started with its standard error inherited. Read from the code, not measured.

## Acceptance criteria

- [x] A unit test shows the helper's standard error bytes in the `--stderr` file, and on the process's standard error without the option.

## Notes

- Done in e8e8aab803. Cause: the helper always inherited standard error. It is now piped and copied to `ProtocolHandlerServices.RedirectedStandardError` when `--stderr` redirects, and inherited otherwise (the test shows it is not piped).

## Log

- 2026-12-24: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 4118276c.
- 2026-12-28: Doing -> Done. CI run 52321567200 passed
