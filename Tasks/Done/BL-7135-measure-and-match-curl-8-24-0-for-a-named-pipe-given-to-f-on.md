---
id: BL-7135
title: Measure and match curl 8.24.0 for a named pipe given to -F on Windows
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Core/Curl.Core.UnitLibrary/Multipart, Transfer/Core/Curl.Core.UnitTests/Multipart, Hosts/Curl/Curl.Console.UnitTests]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7135 — Measure and match curl 8.24.0 for a named pipe given to -F on Windows

## Goal

A named pipe given to `-F name=@<pipe>` on Windows gets the exit code, stderr and request bytes curl 8.24.0 gives.

## Context

Found during BL-7043. Measured once, Windows: curl 8.24.0 refused a named pipe (also a multi-instance one) under `-F` with exit 26, where ADR-0097 sends its contents. Curl's own answer was not re-measured beside it.

## Acceptance criteria

- [x] A test pins the answer re-measured from curl 8.24.0 for a named pipe under `-F`, and ADR-0097 (or an ADR that supersedes it) agrees with it.

## Notes

Re-measured with curl 8.24.0 (Windows): one-instance pipe exit 26 before connecting, two exit 26 at the send, three or more chunked and exit 0. Curl sent `Content-Length` with the instance count and exit 0. Cause: the 8.21.0 rule of ADR-0097. Fixed by opening a local pipe three times (ADR-1774); measured after the fix with 1, 2 and 3 instances, matching. `Measure-CodeQuality.ps1 -Library Curl.Core.UnitLibrary` over every reaching test project listed two members of this change, both since fixed and re-checked from Curl.Core.UnitTests coverage alone.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: b92e68a6.
- 2026-12-23: Doing -> Done. CI run 51310824410 passed on Windows, Linux and quality; macOS tests are skipped
