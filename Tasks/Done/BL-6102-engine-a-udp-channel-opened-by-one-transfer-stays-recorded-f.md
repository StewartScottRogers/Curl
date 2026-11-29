---
id: BL-6102
title: engine: a UDP channel opened by one transfer stays recorded for the next transfers
priority: Low
assignee: Claude
pipeline: feature
depends-on: [BL-6097]
touches: [Curl.Engine.UnitLibrary/ConnectionEndPointRecorder.EndPoints.cs, Curl.Engine.UnitTests/ConnectionEndPointRecorderDatagramClearTests.cs]
requirement: none
created: 2026-11-28
completed: 2026-11-28
---
# BL-6102 — engine: a UDP channel opened by one transfer stays recorded for the next transfers

## Goal

`ConnectionEndPointRecorder.Clear` forgets the earlier transfer's UDP channel, so a later transfer reports only its own local end and open time.

## Context

Found by reading the code while doing BL-6097 (2026-11-28). `ClearEndPoints` never resets `DatagramOpenedAt` or `DatagramLocalEndPoint`, so after a `tftp` or `coap` transfer, `RecordDatagramChannel` ignores the next transfer's channel, and a later failed connect of another URL is treated as one that opened a channel (ADR-1479).

## Acceptance criteria

- [x] After `Clear`, `DatagramOpenedAt` and `DatagramLocalEndPoint` are null and the next channel is recorded.
- [x] A focused unit test in the fixed library's `.UnitTests` project pins the behaviour (ADR-0482).
- [x] `Measure-CodeQuality.ps1` reports no member this task changes or adds outside a gate.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- `ClearEndPoints` now nulls both datagram properties; tests in
  `Curl.Engine.UnitTests/ConnectionEndPointRecorderDatagramClearTests.cs`. No ADR: a bug fix
  that makes `Clear` do what its name says.
- 2026-11-28: build clean (0 warnings), fast tests green, and
  `Measure-CodeQuality.ps1 -Library Curl.Engine.UnitLibrary` reports 0 failing members.

## Log

- 2026-11-28: Created.
- 2026-11-28: Backlog -> Doing. Criteria at claim: 38a3aee3 48cc034b d08bff81 3d836d5e.
- 2026-11-28: Doing -> Done. ConnectionEndPointRecorder.Clear now forgets the earlier transfer's datagram channel.
