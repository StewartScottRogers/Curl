---
id: BL-7620
title: Keep every connection detail of parallel transfers apart
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitLibrary]
requirement: none
created: 2026-12-29
completed: 2026-12-29
---
# BL-7620 — Keep every connection detail of parallel transfers apart

## Goal

With `-Z`, `-w` reports each transfer's own end points, connect times, `%{errno}`, proxy error and response codes.

## Context

Found by lane 4 during BL-7615, which settled the CONNECT reply fields. The other fields of the shared `ConnectionEndPointRecorder` (end points, `connectionRecorded`, connect timings, `osErrno`, `proxyError`, response codes) are still shared among transfers.

## Acceptance criteria

- [x] Tests with two overlapping transfers show each mixed value first, then pass.
- [x] Every field of the recorder is per transfer, or Notes says why it may be shared.
- [x] `libcurl` multi transfers are checked for the same fault.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Every mutable field of `ConnectionEndPointRecorder` now lives in one `TransferRecording` per async flow (`ConnectionEndPointRecorder.PerTransfer.cs`); only readonly things are shared. The redirect follower's flow keeps a hop's recording, so `%{errno}`, codes and end points carried to the next hop stay the transfer's own.
- `libcurl` easy and multi transfers are not affected: `ManagedCurlEngine.CreateDispatcher` builds a new recorder for every perform. Only the curl tool's runner shares one.
- The three tests of `ConnectionEndPointRecorderParallelTransferTests` failed on the old library with the other transfer's values, then passed. CI run 52618173248 passed.

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: eb3af557 29e619a0 5ceaf4ef c271975f efc6e1b7.
- 2026-12-29: Doing -> Done. CI run 52621378998 passed
