---
id: BL-7348
title: Find why the silent-server socket action test fails on a busy computer
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitTests/Cgr034Tests.cs]
requirement: none
created: 2026-12-24
completed:
---
# BL-7348 — Find why the silent-server socket action test fails on a busy computer

## Goal

`SocketAction_TimeoutAgainstASilentServer_TellsTheTimeoutThenRemoveWithOperationTimedOut` passes on a busy computer.

## Context

Seen once by session lane 3 on 2026-12-24 in a full Engine run on Windows, with other lanes building and testing on the same computer: `Failed in 13566 ms (arrange 0, act 0, assert 0)`. The output was filtered, so
the assertion message was not kept. The same binaries then passed the whole Engine suite twice, and so did three runs before. 13.5 s is about three attempts of 4 s, the most the test makes (BL-5871), which points to a
starved computer, but that is a guess.

## Acceptance criteria

- [ ] The test's failure message on a starved computer is recorded in Notes.
- [ ] The test no longer depends on how fast the computer runs it, or Notes say why it must.
- [ ] It still fails when the engine does not tell the timeout or the removal.

## Notes

- Put back unfinished by session lane 2 on 2026-12-24 for a CI fix. Read from the code, not yet run: the engine keeps a
  transfer's socket-wait deadline on `GetUtcNow` and its `--max-time` timer on `CreateTimer`, so a clock that stands still
  until the test advances it (`ManualTimerTimeProvider`, plus `GetUtcNow` moving with its ticks) removes the timing: act
  until the callback tells `CURL_POLL_IN`, advance 4001 ms, act once more. The failure message has not been reproduced.

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 3e7da633 2f0811fb d23d9149.
- 2026-12-24: Doing -> Backlog. put back for an urgent CI fix (WaitForHostWithinMaxTimeAsync coverage); see Notes
- 2026-12-25: Backlog -> Doing. Criteria at claim: 3e7da633 2f0811fb d23d9149.
