---
id: BL-7348
title: Find why the silent-server socket action test fails on a busy computer
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitTests]
requirement: none
created: 2026-12-24
completed: 2026-12-25
---
# BL-7348 — Find why the silent-server socket action test fails on a busy computer

## Goal

The Engine's socket-action tests, `SocketAction_TimeoutAgainstASilentServer_...` and `SocketAction_ConnectCompletesAtOnceThenReadWaits_...` among them, pass on a busy computer.

## Context

Seen once by session lane 3 on 2026-12-24 in a full Engine run on Windows, with other lanes building and testing on the same computer: `Failed in 13566 ms (arrange 0, act 0, assert 0)`. The output was filtered, so
the assertion message was not kept. The same binaries then passed the whole Engine suite twice, and so did three runs before. 13.5 s is about three attempts of 4 s, the most the test makes (BL-5871), which points to a
starved computer, but that is a guess.

## Acceptance criteria

- [x] The failure messages of both tests on a starved thread pool are recorded in Notes.
- [x] Neither test, nor the others that use the same settle limit, depends on how fast the computer runs it, or Notes say why it must.
- [x] The silent-server test still fails when the engine does not tell the timeout or the removal.

## Notes

- Put back unfinished by session lane 2 on 2026-12-24 for a CI fix. Read from the code, not yet run: the engine keeps a
  transfer's socket-wait deadline on `GetUtcNow` and its `--max-time` timer on `CreateTimer`, so a clock that stands still
  until the test advances it (`ManualTimerTimeProvider`, plus `GetUtcNow` moving with its ticks) removes the timing: act
  until the callback tells `CURL_POLL_IN`, advance 4001 ms, act once more. The failure message has not been reproduced.

Session lane 2, 2026-12-25. Widened by the coordinator to cover `SocketAction_ConnectCompletesAtOnceThenReadWaits_KickTellsTheSocketForReadingAndTheDeadline`,
which failed in CI run 51740025137 (7372e2cea9, Windows): expected `In`, actual `Out`.

Reproduced by blocking every thread-pool worker of the test process for 40 s (`SetMaxThreads` to the core count, one sleeping item per worker), 3 runs a test:
- Kick test, before: 3 of 3 failed, `expected: In  actual: Out` (the CI message), 33 s each. After: 0 of 3 failed, 40 s each.
- Silent-server test, before: 1 of 3 failed, `System.InvalidOperationException: Nullable object must have a value` (the socket callback was never told: the real 4 s `--max-time` passed first). After: 0 of 3 failed.
- The classes together, before: `SocketActionAsync_DeadlineExactlyNow_LetsTheTransferGoOnUntilItTimesOut` failed after 30 s, `expected: (Ok, 0) actual: (Ok, 1)`. After: 154 passed. In each of those two class runs one further test failed because my temporary report file was locked; it is not a result about the test.

Causes, both in the tests:
- A socket action waits at most `SocketWaitSettleLimit` for the transfer's next wait. The tests set 30 s (2 s in two), and on a starved pool the transfer's continuation had not run by then. Now `SocketWaitPatience.Limit`, 5 minutes, a hang limit.
- The silent-server test had a real `--max-time` of 4 s. Its clock now stands still until the test advances it.

Not a product fault: after a settle limit passes with the transfer between waits, the timer callback gives 0 (ADR-0986), so an application acts again and is then told the read wait.
BL-7219's `StreamConnection` change is not involved: these tests' dialer returns its own `IConnection`, and `StreamConnection` is made only by `TcpDialer` and `TcpPendingConnection`.

Checks: Curl.Engine.UnitTests on Windows 3725 passed, 7 skipped. Two engine mutations (no `Remove` told; no running timer) each fail the silent-server test. Curl.Conformance.UnitTests 4713 passed, 1 skipped. No product code changed.
- **Closing, 2026-12-25.** The coordinator asked for the wider criteria on 2026-12-25, checked them against the evidence above, and claimed the task again with them. CI run 51762016590 on `02d9489c44`, which holds the change, passed.

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 3e7da633 2f0811fb d23d9149.
- 2026-12-24: Doing -> Backlog. put back for an urgent CI fix (WaitForHostWithinMaxTimeAsync coverage); see Notes
- 2026-12-25: Backlog -> Doing. Criteria at claim: 3e7da633 2f0811fb d23d9149.
- 2026-12-25: Doing -> Backlog. the coordinator widened its criteria while it was claimed; claiming it again with them
- 2026-12-25: Backlog -> Doing. Criteria at claim: 8b80894a 7322fea3 b852607e.
- 2026-12-25: Doing -> Done. CI run 51762016590 passed
