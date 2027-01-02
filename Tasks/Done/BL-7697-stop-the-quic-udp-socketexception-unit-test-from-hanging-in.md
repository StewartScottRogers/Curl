---
id: BL-7697
title: Stop the QUIC UDP SocketException unit test from hanging in CI
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Wire/Quic/Curl.Quic.UnitTests]
requirement: none
created: 2027-01-01
completed: 2027-01-01
---
# BL-7697 — Stop the QUIC UDP SocketException unit test from hanging in CI

## Goal

The QUIC unit test about a UDP socket's SocketException cannot hang.

## Context

DarkFactory/SessionLanes/Handover.md, 2026-12-31: the test hung for 2 minutes in CI on commit 41c31d2c3a and passed on the next commit.

## Acceptance criteria

- [x] The Notes name the race that let the test wait for ever.
- [x] The test waits on nothing that can be missed and passes 200 runs in a row.

## Notes

- The test is `AcceptUnidirectionalStreamAsync_ReceiveAbortedWithoutACancel_FailsWithRecvError`, UDP row (CI run 53042728053). The race: `SemaphoreSlim` ends a cancelled wait asynchronously, so the failure queued just after `Accept`'s wake could still complete the cancelled receive. It threw the aborted error, the connection rightly took it for its own cancel, and the one queued failure was gone, so `accept` waited for ever. BL-7692 (44eb8e5844, after 41c31d2c3a) fixed that.
- Left over, read from the code and not reproduced: a datagram still arriving from the handshake can make `accept` wake the loop again just as the receive throws, losing the one failure the same way. The test now uses `QuicTestLiveChannel.BreakReceives`, which fails that receive and every later one.
- 200 runs of each row (UDP and tunnel) passed in a row, by a temporary repeating test not committed.

Stopped 2027-01-01 at the factory's close. Its work is on master and tagged v1.0.3. Next: close it when a green CI run covers it (DarkFactory/SessionLanes/Handover.md).

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 908ae86d 97bac394.
- 2027-01-01: Doing -> Done. CI run 53177861323 passed
