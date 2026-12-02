---
id: BL-6204
title: Fix CI failure UpstreamCase_RunThroughCurl_HoldsTheRatchet on Linux
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Conformance.UnitTests, Curl.Conformance.UnitLibrary]
requirement: none
created: 2026-12-02
completed:
---
# BL-6204 — Fix CI failure UpstreamCase_RunThroughCurl_HoldsTheRatchet on Linux

## Goal

`UpstreamCase_RunThroughCurl_HoldsTheRatchet` passes on Windows, Linux and macOS, so the `CI` workflow on the shift's branch is green again.

## Context

Filed by the dark factory's CI watch (BL-987). `UpstreamCase_RunThroughCurl_HoldsTheRatchet` failed on Linux in CI run 46967459447 (https://github.com/StewartScottRogers/Curl/actions/runs/46967459447). First failing commit: 46b54aaa.

    Test method Curl.Conformance.UpstreamConformanceTests.UpstreamCase_RunThroughCurl_HoldsTheRatchet threw exception:

Failing data rows: `test1590 [imap]: IMAP cleanup before a connection was created`.

Lanes test only on Windows, so reproduce with `gh run view 46967459447 --log-failed` and fix it platform-neutrally (CLAUDE.md, "Tests pass on Windows, Linux and macOS").

## Acceptance criteria

- [ ] `UpstreamCase_RunThroughCurl_HoldsTheRatchet` passes locally, and the `CI` workflow passes on Windows, Linux and macOS for the commit that lands the fix.

## Notes

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: bf51ea8b.
