---
id: BL-6720
title: Fix CI failure Bl6698LinkedFileOptionTests on macOS
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console.UnitTests/Bl6698LinkedFileOptionTests.cs]
requirement: none
created: 2026-12-11
completed: 2026-12-11
---
# BL-6720 — Fix CI failure Bl6698LinkedFileOptionTests on macOS

## Goal

The two BL-6698 link tests pass on macOS as well as Linux.

## Context

CI run 48735244344, commit 49f0cf74c6, macOS only. The product is right (exit 2, file named as given). The error text is word-wrapped at the terminal width with a `curl: ` prefix on each line, and macOS's long temp path (`/var/folders/...`) makes the wrap fall inside the expected substring (actual: `curl: The file '<path>' \ncurl: provided to --crlfile does not exist`). The test must compare the message with the wrapping removed.

## Acceptance criteria

- [x] The tests compare the message with line wraps (`\ncurl: `) removed, so a long temp path cannot break the expected substring.
- [x] Curl.Console.UnitTests pass on Windows (macOS verified by the next CI run).

## Notes

## Log

- 2026-12-11: Created.
- 2026-12-11: Backlog -> Doing. Criteria at claim: 7f9c23fa 80bf7a91.
- 2026-12-11: Doing -> Done. Tests unwrap the runner's word-wrapped message; macOS verified by the next CI run (the tests are skipped on Windows).
