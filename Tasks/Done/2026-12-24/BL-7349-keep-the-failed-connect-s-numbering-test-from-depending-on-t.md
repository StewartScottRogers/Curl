---
id: BL-7349
title: Keep the failed connect's numbering test from depending on the thread pool
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitTests/PoolingConnectorMultiplexingTests.cs]
requirement: none
created: 2026-12-24
completed: 2026-12-24
---
# BL-7349 — Keep the failed connect's numbering test from depending on the thread pool

## Goal

`ConnectAsync_AConnectThatFails_TakesItsNumberBeforeItWakesTheWaitingTransfer` passes however busy the computer is.

## Context

Added in BL-7329. It failed once on 2026-12-24 on Windows, in a run of all the Networking unit tests of commit 8fb76731a1 (7,414 others passed), after
10,008 ms:

```
Assertion failed. Expected condition to be true.
actual: false
Assert.IsTrue(isNumbered)
ACT failed connect number: 0
```

The test holds the cache's lock and waits up to 10 seconds for the failed connect to take its number. The connect goes on with a thread of the
thread pool, so the likely cause is that no pool thread came free. Between the failure and the number, `PoolingConnector.OpenAsync` takes no lock.

## Acceptance criteria

- [x] The old test fails with this message when every pool thread is taken, and the new one passes then.
- [x] The new test still fails when the change BL-7329 made to `PoolingConnector.OpenAsync` is undone.

## Notes

Proof that the test was at fault, on Windows on 2026-12-24. With 2,000 blocking work items queued on the thread pool first, the old test fails after
10 s with the message above, and the new one passes in 0.1 s. With BL-7329's change to `PoolingConnector.OpenAsync` undone the new test fails, so
it still guards the order.

The new test ends the failed connect on a thread of its own. All Networking unit tests: 7,418 passed and none failed on Windows before the push.

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 0b722b8f 10ab5924.
- 2026-12-24: Doing -> Done. CI run 51668286012 passed
