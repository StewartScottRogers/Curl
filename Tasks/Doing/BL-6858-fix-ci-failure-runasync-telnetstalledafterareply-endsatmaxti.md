---
id: BL-6858
title: Fix CI failure RunAsync_TelnetStalledAfterAReply_EndsAtMaxTimeWithCurlsTelnetMessage on Linux and macOS
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Hosts/Curl/Curl.Console.UnitTests/CurlCommandRunnerMaxTimeTests.cs]
requirement: none
created: 2026-12-17
completed:
---
# BL-6858 — Fix CI failure RunAsync_TelnetStalledAfterAReply_EndsAtMaxTimeWithCurlsTelnetMessage on Linux and macOS

## Goal

The Console max-time telnet test passes on Windows, Linux and macOS.

## Context

CI run 50003159974 failed on Linux and macOS: the test expected 'Timeout was reached' (BL-6848) but got 'Time-out'. The runner gives telnet an empty seekable MemoryStream as standard input, which the handler reads as a sized upload read to its end (curl 8.24.0 keeps Time-out then); real standard input is not seekable. Whether the loop has polled the empty read before -m passes is timing-dependent.

## Acceptance criteria

- [ ] The test gives telnet an unseekable empty standard input and passes on every platform.
- [ ] `dotnet build` is clean and the Console and Telnet fast tests are green.

## Notes

## Log

- 2026-12-17: Created.
- 2026-12-17: Backlog -> Doing. Criteria at claim: b8ce6f5b e6b5de98.
