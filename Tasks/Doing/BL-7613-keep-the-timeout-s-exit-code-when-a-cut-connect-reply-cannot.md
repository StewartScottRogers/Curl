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
completed:
---
# BL-7613 — Keep the timeout's exit code when a cut CONNECT reply cannot be written out

## Goal

When `-m` or `--connect-timeout` ends a stalled CONNECT reply, a failing or blocked `-D` or `-i` output changes neither the exit code nor the end of the wait, as in curl 8.24.0.

## Context

Found by the shift-end review of 2026-12-29 (`347077159a..e70289edee`) by reading the code; not reproduced yet. The part of the reply that arrived is written inside the callers' `catch` block. An `IOException` there replaces the cancellation and skips `connection.DisposeAsync()` (`TcpConnector.HttpProxyTunnel.cs:222`, `TcpConnector.UdpTunnel.cs:349`). The write uses `CancellationToken.None`, so a pipe nobody reads can hold it for ever.

## Acceptance criteria

- [ ] curl 8.24.0 is measured for a stalled reply with an output that fails and with a pipe nobody reads, and Curl's exit code and end are the same.
- [ ] The connection is disposed on every path, and unit tests pin the failing and the blocked output.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 06a430c5 47185487 c271975f efc6e1b7.
