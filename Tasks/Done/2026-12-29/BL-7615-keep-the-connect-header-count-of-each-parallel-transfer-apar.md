---
id: BL-7615
title: Keep the CONNECT header count of each parallel transfer apart
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitLibrary/ConnectionEndPointRecorder.ProxyConnect.cs]
requirement: none
created: 2026-12-29
completed: 2026-12-29
---
# BL-7615 — Keep the CONNECT header count of each parallel transfer apart

## Goal

With `-Z`, each transfer reports the count of its own CONNECT reply.

## Context

Found by the shift-end review of 2026-12-29 (`347077159a..e70289edee`) by reading the code; not reproduced yet. `connectReplyHeaderCounting` and `countingEvents` are plain fields on the one recorder that all transfers share (`EngineComposition.cs:185`), while `ConnectionCounts` in the same class is `AsyncLocal` for that reason. A second transfer overwrites the first one's rule, so `%{num_headers}` can be wrong. Other proxy reply fields in the class had this before.

## Acceptance criteria

- [x] A test with two overlapping transfers, `ftp` and `http` through a proxy, shows the mixed state and then passes.
- [x] Every proxy reply field of the recorder is kept per transfer, or Notes says why it may be shared.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- The test with overlapping `ftp` and `http` transfers gave the `ftp` one the `http` reply's status and counts before the
  fix.
- Every field of `ConnectionEndPointRecorder.ProxyConnect.cs` is now in one `AsyncLocal` object per transfer, but for
  `lastHopConnectResponseCode`: a redirect's next hop needs it, and what one `ExecuteAsync` sets in an `AsyncLocal` the
  next cannot see. It is read only when following a redirect, as the earlier hop's end points are.
- Found, not changed: the recorder's other per-transfer fields (first connection's end points, `connectionRecorded`,
  connect timings, `osErrno`, `proxyError`, response codes) are still shared under `-Z`.
- Committed as `fix(engine): BL-7615`.
- CI run 52610702320 passed (build, fast tests, gates).

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 8f724520 92b9419b c271975f efc6e1b7.
- 2026-12-29: Doing -> Done. CI run 52613834525 passed
