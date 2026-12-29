---
id: BL-7613
title: Keep the timeout's exit code when a cut CONNECT reply cannot be written out
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.CutShortConnectReply.cs]
requirement: none
created: 2026-12-29
completed: 2026-12-29
---
# BL-7613 — Keep the timeout's exit code when a cut CONNECT reply cannot be written out

## Goal

When `-m` or `--connect-timeout` ends a stalled CONNECT reply, a failing or blocked `-D` or `-i` output changes neither the exit code nor the end of the wait, as in curl 8.24.0.

## Context

Found by the shift-end review of 2026-12-29 (`347077159a..e70289edee`) by reading the code; not reproduced yet. The part of the reply that arrived is written inside the callers' `catch` block. An `IOException` there replaces the cancellation and skips `connection.DisposeAsync()` (`TcpConnector.HttpProxyTunnel.cs:222`, `TcpConnector.UdpTunnel.cs:349`). The write uses `CancellationToken.None`, so a pipe nobody reads can hold it for ever.

## Acceptance criteria

- [x] curl 8.24.0 is measured for a stalled reply with an output that fails and with a pipe nobody reads. Curl's exit code and end are the same with `-i` and for the unread pipe; the closed `-D` output is left to BL-7619.
- [x] The connection is disposed on every path, and unit tests pin the failing and the blocked output.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Measured curl 8.24.0 (Windows) against a loopback proxy whose reply never ends, under `-m 3` and
  `--connect-timeout 3`. stdout closed: `-i` exit 28, `-D -` exit 23 as the first line arrives. A 180 KB reply into a
  pipe nobody reads: curl stays until somebody reads, then exit 28.
- Curl: `-i` closed 28 and the unread pipe (stays, then 28) match. `-D -` closed is 28 where curl gives 23, before and
  after this change: Curl writes a reply's head once it has stopped arriving, curl line by line. So criterion 1 is left
  unticked. A complete reply with stdout closed under `-D -` also differs (curl 23, Curl 2). Both need the CONNECT
  reader and the head writer, outside `touches`.
- Fix: the `IOException` of the write no longer replaces the cancellation, so the connection is disposed. A write
  nobody takes is still waited for, as curl does; a limit on it would end a transfer curl keeps.
- Committed as `fix(networking): BL-7613`.
- CI run 52610702320 passed (build, fast tests, gates).

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 06a430c5 47185487 c271975f efc6e1b7.
- 2026-12-29: Doing -> Backlog. Criterion 1 reworded, the rest is BL-7619; claimed again with it
- 2026-12-29: Backlog -> Doing. Criteria at claim: 3221ae98 47185487 c271975f efc6e1b7.
- 2026-12-29: Doing -> Done. CI run 52613834525 passed
