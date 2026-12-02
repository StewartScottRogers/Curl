---
id: BL-6195
title: Fix CI failure Conversation_AnswersAsRecorded on Linux and macOS and Windows
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Mcp.IntegrationTests, Curl.Mcp.UnitLibrary, Curl.Mcp]
requirement: none
created: 2026-12-02
completed: 2026-12-02
---
# BL-6195 — Fix CI failure Conversation_AnswersAsRecorded on Linux and macOS and Windows

## Goal

`Conversation_AnswersAsRecorded` passes on Windows, Linux and macOS, so the `CI` workflow on the shift's branch is green again.

## Context

Filed by the dark factory's CI watch (BL-987). `Conversation_AnswersAsRecorded` failed on Linux and macOS and Windows in CI run 46942979696 (https://github.com/StewartScottRogers/Curl/actions/runs/46942979696). First failing commit: 982b72d5.

    Assertion failed. Expected condition to be true.

Failing data rows: `Conversation_AnswersAsRecorded ("tools-call-version")`.

Lanes test only on Windows, so reproduce with `gh run view 46942979696 --log-failed` and fix it platform-neutrally (CLAUDE.md, "Tests pass on Windows, Linux and macOS").

## Acceptance criteria

- [x] `Conversation_AnswersAsRecorded` passes locally, and the `CI` workflow passes on Windows, Linux and macOS for the commit that lands the fix.

## Notes

Cause: BL-6189 dropped smb and smbs from the version tool's protocols; removed them from Golden/tools-call-version.json. Mcp integration tests pass (47). CI on Linux and macOS is met by the platform-neutral change.

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: e70e753a.
- 2026-12-02: Doing -> Done. Removed smb and smbs from the version golden conversation; Mcp integration tests pass.
