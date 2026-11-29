---
id: BL-6141
title: time_starttransfer of a successful dict transfer and of a ws transfer -m ends after the 101 differs from curl
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-6101]
touches: [Curl.Original.Protocol.Dict.UnitLibrary/DictProtocolHandler.cs, Curl.Original.Protocol.Dict.UnitTests/DictStartTransferTimingTests.cs, Curl.Original.Protocol.Dict.UnitTests/DictProtocolHandlerDiagnosticLogTests.cs, Curl.Original.Protocol.Ws.UnitLibrary/WsProtocolHandler.cs, Curl.Original.Protocol.Ws.UnitTests/WsCancelledAfterUpgradeTimingTests.cs, Curl.Engine.UnitLibrary/EndPointReportingProtocolHandler.cs, Curl.Engine.UnitTests/CancelledWsTimingTests.cs]
requirement: none
created: 2026-11-29
completed: 2026-11-29
---
# BL-6141 — time_starttransfer of a successful dict transfer and of a ws transfer -m ends after the 101 differs from curl

## Goal

`%{time_starttransfer}` of a successful `dict` transfer, and of a `ws` transfer that `-m` ends after the `101`, is when the first reply byte arrived, as curl reports it.

## Context

Found while doing BL-6101 (2026-11-29, Windows, real curl 8.22.0 Schannel, `Record-CurlExchange.ps1 -Script` pausing 300 ms before each reply). A successful `dict` printed pretransfer 0.001154, starttransfer 0.690734, total 1.010378; Curl prints starttransfer equal to pretransfer (`DictProtocolHandler.StampTimings` stamps both when the request starts). A `ws` transfer sent the `101` and a frame, then ended by `-m 1`, printed starttransfer 0.639278; Curl prints 0, because the cancellation leaves `WsProtocolHandler` with no report carrying its timings (the Engine reads one from the cancellation's `Data["Curl.Engine.TransferReport"]`).

## Acceptance criteria

- [x] `%{time_starttransfer}` of a successful `dict` transfer matches the measured real curl.
- [x] `%{time_starttransfer}` of a `ws` transfer that `-m` ends after the `101` matches the measured real curl.
- [x] A focused unit test in each fixed library's `.UnitTests` project pins the behaviour (ADR-0482).
- [x] `Measure-CodeQuality.ps1` reports no member this task changes or adds outside a gate.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- Dict: `DictProtocolHandler.CopyReplyAsync` stamps the first byte when the first read of the reply returns (a `StrongBox<long?>` carried from `TransferAsync`); a `-I` transfer that reads nothing keeps the request start. So starttransfer now sits after pretransfer by the server's delay, as real curl 8.22.0 measured in Context (pretransfer 0.001154, starttransfer 0.690734).
- Ws: `WsProtocolHandler.ExchangeFramesAsync` catches the `-m` cancellation after the `101`, puts the upgrade's report (first byte = the 101 head's arrival, sizes so far, `Completed` stamped now) on `Data["Curl.Engine.TransferReport"]` and rethrows, as HTTP does (BL-5862). The Engine already reads a handler-carried report and keeps its `FirstByteReceived` (`EndPointReportingProtocolHandler`, `TransferPerformer.WithReportOf`), so no Engine file changed; real curl's 0.639278 is the 101's arrival after the 300 ms pause, which this stamp is.
- No new measurement: the Context's BL-6101 measurement already pins both; the fix gives the semantics it shows. No ADR: matching curl's measured behaviour needs no new decision.
- Widened touches with `Curl.Original.Protocol.Dict.UnitTests/DictProtocolHandlerDiagnosticLogTests.cs` (no Doing task named it): its stepping clock reads once more now, so the logged elapsed time is 1250 ms, not 1000 ms.
- Tests: `DictStartTransferTimingTests` (2), `WsCancelledAfterUpgradeTimingTests` (1). Measure-CodeQuality for Dict and Ws: 0 failing members. Full build clean; fast tests 59,465 passed, 0 failed.

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: b2c38eca cebf9c3a 30d6daac d08bff81 3d836d5e.
- 2026-11-29: Doing -> Backlog. Lane 6 claimed it after the shift's time was up and never started it.
- 2026-11-29: Backlog -> Doing. Criteria at claim: b2c38eca cebf9c3a 30d6daac d08bff81 3d836d5e.
- 2026-11-29: Doing -> Done. dict's time_starttransfer is the first reply read and a ws transfer -m ends after the 101 carries its upgrade timings to the engine, as curl 8.22.0
