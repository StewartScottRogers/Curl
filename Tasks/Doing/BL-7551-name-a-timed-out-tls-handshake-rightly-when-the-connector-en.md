---
id: BL-7551
title: Name a timed-out TLS handshake rightly when the connector ends late
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpTransferDeadline.cs]
requirement: none
created: 2026-12-28
completed:
---
# BL-7551 — Name a timed-out TLS handshake rightly when the connector ends late

## Goal

An `http` or `https` connect that a time limit ends gives the same text whether the cancelled connector ends at once or late, so `--connect-timeout` during a TLS handshake always says `Connection timed out after N milliseconds`, as curl 8.24.0 does.

## Context

Found by session lane 6 on 2026-12-28 from lane 2's red check, run 52342008795, Windows job: `ExecuteAsync_HandshakeOutlastsTheLimit_FailsWithExit28AndTheTimedOutAfterMillisecondsText (1000,null,1000)` got `Connection timeout after 1000 ms`.

- `HttpTransferDeadline.WhatTheEndedConnectLeftAsync` waits `ConnectorUnwindGrace`, 100 ms of real time, for the cancelled connect to end. When it ends later, the handler does not learn that the TCP connection was open, nor that a name was being resolved, nor the connection number, and uses the connect timeout's words with `#0`.
- The test took 3414 ms on that runner, so its threads were starved. The cause was read from the code and the log; it was not reproduced.
- The case has no `-m`. BL-7548, about `-m`'s two timers, does not settle it.
- The wait is short because a connector that never ends would hold the transfer that long past its limit (BL-5660).

## Acceptance criteria

- [ ] A deterministic, platform-neutral unit test in `Curl.Original.Protocol.Http.UnitTests`, in which the connector ends later than 100 ms after its cancellation, fails before the fix and passes after it.
- [ ] A connector that never ends still leaves the transfer ending at a bounded time, pinned by a test.
- [ ] The changed library stays inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 07c516de 1222ab1d 8dcd0959.
