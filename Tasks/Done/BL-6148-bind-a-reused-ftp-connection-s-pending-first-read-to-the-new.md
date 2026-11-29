---
id: BL-6148
title: Bind a reused FTP connection's pending first read to the new transfer's cancellation token
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Original.Protocol.Ftp.UnitLibrary/FtpControlChannel.cs, Curl.Original.Protocol.Ftp.UnitTests/FtpKeptConnectionPendingReadTests.cs]
requirement: none
created: 2026-11-29
completed: 2026-11-29
---
# BL-6148 — Bind a reused FTP connection's pending first read to the new transfer's cancellation token

## Goal

When a transfer reuses a kept FTP connection whose control read is still running, its own
`-m` and `--connect-timeout` can end the wait. A cancellation from the previous transfer's
token never surfaces as the new transfer's failure.

## Context

Found by the shift-end review of 2026-11-28 (ADR-0710). The silent-failure-hunter found it,
and the code-reviewer noted it as a watch item, in `e3ec942795...12e74e8dea` (BL-6138).

In active mode, `AcceptWatchingControlAsync` starts a control read with
`FtpControlChannel.WaitForBytesAsync()`. That read runs `FillAsync` under transfer 1's
`context.CancellationToken`. BL-6138 hands the unfinished read to the kept connection through
`TakeUnreadBytesAsync()` (`Curl.Original.Protocol.Ftp.UnitLibrary/FtpControlChannel.cs:145`).
The next transfer then picks it up with `ReadFirst(unread)` (line 170). `BufferAsync` (line 177)
awaits `unread` with no token of its own. The callers are at `FtpSession.cs:561`, `:2035` and `:3096`.

This leaves two problems:

- **Hang:** if the server stays silent, transfer 2's own limits cannot cancel the pending read,
  so e.g. `curl -P - ftp://h/a ftp://h/b -m 5` can wait past 5 seconds.
- **Wrong failure:** `FillAsync` catches only `IOException`. If transfer 1's token is cancelled
  after it ends, transfer 2 fails with an `OperationCanceledException` it never caused.

Before BL-6138, a reused connection's first bytes were always a finished array.

## Acceptance criteria

- [x] `BufferAsync`, or its caller, awaits the pending read under the current transfer's cancellation token (for example `unread.WaitAsync(token)`).
- [x] A test in `Curl.Original.Protocol.Ftp.UnitTests` (beside `FtpKeptConnectionPendingReadTests`) leaves a read pending, reuses the connection, and cancels the second transfer's token. The second transfer then ends as a time-out rather than waiting.
- [x] A test shows that cancelling the first transfer's token after it ends does not fail the second transfer, which still reads the reply the pending read delivers.
- [x] The existing `FtpKeptConnectionPendingReadTests` still pass.
- [x] `dotnet build` is clean, the fast tests pass, and `Curl.Original.Protocol.Ftp.UnitLibrary` keeps 100% line and branch coverage.

## Notes

- Fix in `FtpControlChannel`: the read `WaitForBytesAsync` starts takes no token, so the token
  of the transfer that started it cannot fail a later one. `TryFillAsync` (the caller of the
  pending read, `BufferAsync` included) awaits it with `WaitAsync(CancellationToken)`, the
  token as it is at that wait: the current transfer's on a reused connection. A cancelled wait
  leaves the read pending, so no second read starts beside it; closing the connection ends it.
- `--connect-timeout`: a reused connection runs no connect phase, so its channel waits under the
  transfer's own token (`-m`), not `FtpConnectPhaseLimit`. Left so: curl holds only the states
  before `DO` to `--connect-timeout`. No `FtpSession.cs` change was needed.
- "Ends as a time-out": the handler lets the `OperationCanceledException` out, as under `-m`,
  and the engine reports it; the new test pins that and the second transfer's token on it.
- Checks (2026-11-29): `dotnet build` clean. `Curl.Original.Protocol.Ftp.UnitTests` 1410 passed,
  10 skipped (off-Windows cases). `Measure-CodeQuality.ps1 -Library Curl.Original.Protocol.Ftp.UnitLibrary`:
  0 failing members. Whole-solution fast tests: one failure, upstream case 1275 in
  `Curl.Conformance.UnitTests` past its 20-second limit under load; it passed alone in 801 ms,
  is not FTP code, and is filed as BL-6151.
- Platform-neutral: the new tests use only the in-memory fakes.

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: 01200abb 8e6bfe04 1d4c8573 19e00e7a 892d6b7d.
- 2026-11-29: Doing -> Done. A reused FTP connection's pending read is awaited under the new transfer's token and no longer fails with the old one's
