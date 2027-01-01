---
id: BL-7692
title: Fix the flaky QUIC test whose live channel hands a cancelled receive the next failure
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Wire/Quic/Curl.Quic.UnitTests]
requirement: none
created: 2026-12-31
completed: 2026-12-31
---
# BL-7692 — Fix the flaky QUIC test whose live channel hands a cancelled receive the next failure

## Goal

A receive that QuicTestLiveChannel has seen cancelled takes nothing from its queue, so the tests that queue a failure after a wake cannot hang.

## Context

CI run 53042728053 (commit 41c31d2c3a): AcceptUnidirectionalStreamAsync_ReceiveAbortedWithoutACancel_FailsWithRecvError, UDP row, ran for 2 minutes.
SemaphoreSlim ends a cancelled WaitAsync asynchronously, so a release in between still completes it. The cancelled receive then took the queued aborted SocketException,
which the connection rightly ignores as its own cancel. The product is unaffected.

## Acceptance criteria

- [x] A test in Curl.Quic.UnitTests cancels a waiting receive, queues a failure at once and finds that the next receive gets it; it fails without the fix.
- [x] The fast Curl.Quic.UnitTests pass.

## Notes

## Log

- 2026-12-31: Created.
- 2026-12-31: Backlog -> Doing. Criteria at claim: 277a9d82 323d4396.
- 2026-12-31: Doing -> Done. A cancelled receive on the live channel takes nothing; a test reproduces the race.
