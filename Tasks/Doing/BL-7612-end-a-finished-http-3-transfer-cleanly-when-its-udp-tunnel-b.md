---
id: BL-7612
title: End a finished HTTP/3 transfer cleanly when its UDP tunnel breaks during the close
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Wire/Http3/Curl.Http3.UnitLibrary/Http3ClientSession.cs]
requirement: none
created: 2026-12-29
completed:
---
# BL-7612 — End a finished HTTP/3 transfer cleanly when its UDP tunnel breaks during the close

## Goal

A finished `--http3` transfer through a proxy tunnel keeps its result when the tunnel ends just as Curl closes.

## Context

Found by the shift-end review of 2026-12-29 (`347077159a..e70289edee`) by reading the code; not reproduced yet. Since BL-7598 a failed tunnel write throws `UdpTunnelBrokenException`, a `SocketException`; it was an `IOException`. `Http3ClientSession.CloseAsync` ignores only `IOException`, so the exception leaves `DisposeAsync`, `Connection.DisposeAsync` is skipped, and the transfer may end with exit 2 (inferred).

## Acceptance criteria

- [ ] A unit test whose channel fails the CONNECTION_CLOSE write with a `SocketException` reproduces it, then passes.
- [ ] The connection is disposed on that path, and every other caller that closes a QUIC or HTTP/3 session is checked for the same narrow catch.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 7d57c102 6c84888c c271975f efc6e1b7.
