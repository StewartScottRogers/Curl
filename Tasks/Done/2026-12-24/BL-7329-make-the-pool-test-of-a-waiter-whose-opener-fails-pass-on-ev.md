---
id: BL-7329
title: Make the pool test of a waiter whose opener fails pass on every run
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitTests/PoolingConnectorMultiplexingTests.cs]
requirement: none
created: 2026-12-24
completed: 2026-12-24
---
# BL-7329 — Make the pool test of a waiter whose opener fails pass on every run

## Goal

`PoolingConnectorMultiplexingTests.ConnectAsync_WaitingForAConnectThatFails_OpensItsOwn` passes on every run.

## Context

Seen by session lane 6 on 2026-12-24 in `mcr.microsoft.com/dotnet/sdk:10.0`: it failed in one of two full runs of `Curl.Networking.UnitTests`, then passed in 8 runs of its class alone.
The message was not kept, and the cause is not known: the test or the pool. The change under test then did not touch the pool.

## Acceptance criteria

- [x] The cause is shown, and is in the test or, if a real transfer can meet it, fixed in the pool.
- [x] The test passes 200 times in a row while other tests load the computer.
## Notes

Cause (2026-12-24, session lane 6): the pool, not the test. When a connect failed, `PoolingConnector.OpenAsync` woke the waiting transfer
before it took the failed connection's number, so the woken transfer could take that number first. With that gap widened to 50 ms the test failed
with `expected: 1, actual: 0` at `Assert.AreEqual(1L, second.ConnectionNumber)`. The first failure's message was not kept, so that it was the
same failure is inferred, not known.

A real `-Z` transfer can meet it, but only the number is wrong: the two connections swap theirs, in `-v` and `%{conn_id}`. The waiter still opens
its own connection, so the pool hands out no wrong or dead one here. The number is now taken first, pinned by
`ConnectAsync_AConnectThatFails_TakesItsNumberBeforeItWakesTheWaitingTransfer`, which holds the cache's lock and so does not depend on timing.

Not changed: a cancelled connect gives its number only when its caller asks for it (BL-6074), so a waiting transfer can still be numbered
before one. This was read in the code, not reproduced.

Tested: Networking 7,220 passed on Windows and 7,181 on Linux, Engine 3,717 and 3,707, Tls 1,582 and 1,582. On Linux only the two rows of BL-7294 fail.
The test passed 200 times in a row on each, beside the full Networking suite. `Measure-CodeQuality.ps1`: 0 failing members in `Curl.Networking.UnitLibrary`.

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 0ecaa473 28cc1cf3.
- 2026-12-24: Doing -> Done. CI run 51650961901 passed
