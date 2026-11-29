---
id: BL-6141
title: time_starttransfer of a successful dict transfer and of a ws transfer -m ends after the 101 differs from curl
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-6101]
touches: [Curl.Original.Protocol.Dict.UnitLibrary/DictProtocolHandler.cs, Curl.Original.Protocol.Dict.UnitTests/DictStartTransferTimingTests.cs, Curl.Original.Protocol.Ws.UnitLibrary/WsProtocolHandler.cs, Curl.Original.Protocol.Ws.UnitTests/WsCancelledAfterUpgradeTimingTests.cs, Curl.Engine.UnitLibrary/EndPointReportingProtocolHandler.cs, Curl.Engine.UnitTests/CancelledWsTimingTests.cs]
requirement: none
created: 2026-11-29
completed:
---
# BL-6141 — time_starttransfer of a successful dict transfer and of a ws transfer -m ends after the 101 differs from curl

## Goal

`%{time_starttransfer}` of a successful `dict` transfer, and of a `ws` transfer that `-m` ends after the `101`, is when the first reply byte arrived, as curl reports it.

## Context

Found while doing BL-6101 (2026-11-29, Windows, real curl 8.22.0 Schannel, `Record-CurlExchange.ps1 -Script` pausing 300 ms before each reply). A successful `dict` printed pretransfer 0.001154, starttransfer 0.690734, total 1.010378; Curl prints starttransfer equal to pretransfer (`DictProtocolHandler.StampTimings` stamps both when the request starts). A `ws` transfer sent the `101` and a frame, then ended by `-m 1`, printed starttransfer 0.639278; Curl prints 0, because the cancellation leaves `WsProtocolHandler` with no report carrying its timings (the Engine reads one from the cancellation's `Data["Curl.Engine.TransferReport"]`).

## Acceptance criteria

- [ ] `%{time_starttransfer}` of a successful `dict` transfer matches the measured real curl.
- [ ] `%{time_starttransfer}` of a `ws` transfer that `-m` ends after the `101` matches the measured real curl.
- [ ] A focused unit test in each fixed library's `.UnitTests` project pins the behaviour (ADR-0482).
- [ ] `Measure-CodeQuality.ps1` reports no member this task changes or adds outside a gate.
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: b2c38eca cebf9c3a 30d6daac d08bff81 3d836d5e.
- 2026-11-29: Doing -> Backlog. Lane 6 claimed it after the shift's time was up and never started it.
- 2026-11-29: Backlog -> Doing. Criteria at claim: b2c38eca cebf9c3a 30d6daac d08bff81 3d836d5e.
