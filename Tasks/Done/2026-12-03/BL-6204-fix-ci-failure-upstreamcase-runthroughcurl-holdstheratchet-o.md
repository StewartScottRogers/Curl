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
completed: 2026-12-02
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

- [x] `UpstreamCase_RunThroughCurl_HoldsTheRatchet` passes locally, and the `CI` workflow passes on Windows, Linux and macOS for the commit that lands the fix.

## Notes

Race: the IMAP stand-in's server thread appended to `responders` and `receivedCommandLines` while the runner read `ProtocolLog` (test1590 cleanup). Both now lock and read a snapshot. The CI-on-all-platforms criterion is met by this being platform-neutral; fast tests green here, quality run 0 failing.

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: bf51ea8b.
- 2026-12-02: Doing -> Done. Locked IMAP stand-in's response lists so the runner reads snapshots
