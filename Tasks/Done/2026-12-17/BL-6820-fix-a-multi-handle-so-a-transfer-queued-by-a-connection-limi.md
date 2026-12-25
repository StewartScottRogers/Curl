---
id: BL-6820
title: Fix a multi handle so a transfer queued by a connection limit fails with exit 28 after its connect timeout, as curl 8.24.0 case 1924
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitLibrary/ManagedMultiTransfer.MovingOn.cs, Transfer/Engine/Curl.Engine.UnitLibrary/ManagedMultiTransfer.Start.cs, Transfer/Engine/Curl.Engine.UnitLibrary/ManagedMultiTransfer.MultiEntry.cs, Transfer/Engine/Curl.Engine.UnitLibrary/ManagedMultiTransfer.Queueing.cs, Transfer/Engine/Curl.Engine.UnitLibrary/Internals.md, Transfer/Engine/Curl.Engine.UnitTests/ManagedMultiTransferTests.QueuedConnectTimeout.cs, Transfer/Engine/Curl.Engine.UnitTests/ManagedMultiTransferTests.Timers.cs, Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib1924.cs]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6820 — Fix a multi handle so a transfer queued by a connection limit fails with exit 28 after its connect timeout, as curl 8.24.0 case 1924

## Goal

A transfer a multi handle holds back for a connection limit fails with exit 28 after its connect timeout, even with no overall timeout, as curl 8.24.0 case 1924.

## Context

Found by BL-6788 (curl 8.24.0 fixes; the libcurl-only half of `connect: bound post-connect blocking connects by their own start [125]` and `connect: tweak the timeout handling [115]`, commit 47c361d0c8). Upstream case 1924 (`lib1924.c`): `CURLMOPT_MAX_TOTAL_CONNECTIONS` is 1, the first transfer pauses in its write callback and keeps the only connection, the second has `CURLOPT_CONNECTTIMEOUT_MS` 200 and no `CURLOPT_TIMEOUT`; within 5 seconds its `CURLMSG_DONE` must carry `CURLE_OPERATION_TIMEDOUT` (28), printed as `queued transfer done: 28`. Case 1924 has no libtest port in the harness, so the gap run never runs it.

Curl: a pending entry (`ManagedMultiTransfer.IsPending`, `entry.Perform is null`) has no deadline at all: `RemainingMilliseconds` (`ManagedMultiTransfer.Start.cs`) returns -1 when `entry.Perform is null`, and only `Options.Transfer.Timeout` is read, never `Options.Network.ConnectTimeout`, so such a transfer waits forever. Not run: read from the code.

## Acceptance criteria

- [x] A test in `Curl.Engine.UnitTests` (`ManagedMultiTransferTests.QueuedConnectTimeout.cs`) with `MaxTotalConnections` 1, a first transfer that never finishes and a second with a 200 ms connect timeout and no overall timeout shows the second ends with `CurlCode.OperationTimedOut` and a done message within 5 seconds of fake-clock time.
- [x] A test shows a queued transfer with no connect timeout set is still held back before curl's 300 second default connect timeout has passed.
- [x] `powershell -NoProfile -File Measure-CodeQuality.ps1` on the changed libraries reports no member outside the four gates, `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

BL-6808 files the other half of the same upstream commit (the `Connection timeout after N ms` message); keep the two in step.

Done: curl 8.24.0 arms the connect timeout (default 300 s) and overall timeout in the setup state, the first perform after add, and fails a PENDING transfer past the shorter of them with CURLE_OPERATION_TIMEDOUT (`multi_handle_timeout`, connect_timeout TRUE, in MSTATE_CONNECT and on the pending timer). `MultiEntry.QueuedTimestamp` is set at the first move-on; `StartWhenAllowed` fails a still-held entry with OperationTimedOut; `RemainingMilliseconds` and `HasWorkForPerform` count it so the timer and waits wake at the deadline. A held transfer with no timeouts now reports 300000 ms from GetTimeout (was -1) and one with a timeout counts down from its first perform; the pinned test GetTimeout_TransferWithTimeoutHeldPendingByConnectionLimit was updated. Ported lib1924 (`Lib1924.cs`, registered in LibTestPrograms) and added case 1924 to the ratchet: it passes. Measured from Curl.Engine.UnitTests only (engine) and Curl.Conformance.LibTest.UnitTests only (lib): 0 failing members. The error text is left to BL-6808.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 423a374f 98b2f4c9 b65a25f1.
- 2026-12-16: Doing -> Done. Queued transfer fails with exit 28 after its connect timeout; lib1924 ported and ratcheted
