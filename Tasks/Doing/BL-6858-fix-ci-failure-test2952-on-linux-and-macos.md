---
id: BL-6858
title: Fix CI failure test2952 on Linux and macOS
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Conformance/Harness/Curl.Conformance.UnitLibrary/UpstreamCommandLineSplitter.cs, Conformance/Harness/Curl.Conformance.UnitTests/UpstreamCommandLineSplitterTests.cs]
requirement: none
created: 2026-12-17
completed:
---
# BL-6858 — Fix CI failure test2952 on Linux and macOS

## Goal

Upstream case test2952 passes on Linux and macOS CI: the harness splits the case command into words as a shell does, so a URL holding the byte 0xA0 stays one word.

## Context

CI run 50003159974 (Build and test on ubuntu-latest and macos-latest): "test2952 ... expected exit code 3, got 56". `UpstreamCommandLineSplitter` reads the expanded command one character per byte and ends a word at `char.IsWhiteSpace`, which is true for U+00A0 and U+0085; the case's `%ef%bc%a0` (full-width commercial at) holds byte 0xA0, so the URL was cut in two and the second word became a second transfer (the proxy CONNECT, exit 56). Reproduced on Windows by forcing the Unix platform in the harness test. Found after BL-6856.

## Acceptance criteria

- [ ] `UpstreamCommandLineSplitter` ends a word only at an ASCII blank or line break; a byte 0xA0 or 0x85 stays in its word, with a unit test.
- [ ] Case 2952 passes with the harness forced to the Unix platform, and the Conformance harness fast tests pass.

## Notes

## Log

- 2026-12-17: Created.
- 2026-12-17: Backlog -> Doing. Criteria at claim: aa461604 43146ea7.
