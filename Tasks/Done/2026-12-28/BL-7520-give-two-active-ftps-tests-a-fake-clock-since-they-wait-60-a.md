---
id: BL-7520
title: Give two active FTPS tests a fake clock, since they wait 60 and 120 real seconds
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitTests/FtpProtocolHandlerTlsTests.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-28
---
# BL-7520 — Give two active FTPS tests a fake clock, since they wait 60 and 120 real seconds

## Goal

The FTP unit tests finish without waiting on the real clock.

## Context

Found by session lane 3 on 2026-12-27. `ExecuteAsync_ActiveProtPServerAlreadyConnected_StartsTheDataHandshakeBeforeTheTransferReply` takes 1 minute and `ExecuteAsync_ActiveProtP_StartsTheDataHandshakeBeforeTheTransferReply` 2 minutes, so the whole suite takes 2 m 3 s, also in CI before BL-7468. The likely cause, not proven, is that they run FTP's real 60 second waits (the accept timer and the wait for a pending reply, BL-7017) because their `TransferContext` has no `FakeTimeProvider`. No behaviour of Curl changes.

## Acceptance criteria

- [x] Both tests keep what they check and take less than a second; what waited is named in Notes.
- [x] If the wait turns out to be a fault of `FtpSession` (a cancelled transfer that does not end at once), it is fixed there and has a test of its own.
- [x] `dotnet test` of `Curl.Original.Protocol.Ftp.UnitTests` passes and takes less than 20 seconds.

## Notes

- What waited: the real 60 s server response timeout. `MutableContext.Build` takes the token from the mutable object, so `cancel.Cancel()` never reached the transfer. Not a fault of `FtpSession`. The tests now set the token and a stepping TimeProvider; the FTP suite takes about 3 s.
- Commit 642e2c3e6e; CI run 52270308390 passed.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: d9e7070c 42e803fc cccd91c5.
- 2026-12-28: Doing -> Done. CI run 52273131629 passed
