---
id: BL-6100
title: wss and ftps: a failed TLS handshake reports time_total 0; curl reports the elapsed time and phase times
priority: Low
assignee: Claude
pipeline: feature
depends-on: [BL-6097]
touches: [Curl.Engine.UnitLibrary/EndPointReportingProtocolHandler.cs, Curl.Engine.UnitLibrary/EndPointRecordingConnector.cs, Curl.Engine.UnitLibrary/ConnectionEndPointRecorder.cs, Curl.Engine.UnitLibrary/ConnectionEndPointRecorder.FailedHandshake.cs, Curl.Engine.UnitTests/EndPointReportingProtocolHandlerConnectFailureTimingTests.cs]
requirement: none
created: 2026-11-28
completed: 2026-11-28
---
# BL-6100 — wss and ftps: a failed TLS handshake reports time_total 0; curl reports the elapsed time and phase times

## Goal

A non-HTTP transfer of curl's own whose TLS handshake fails reports `%{time_total}`, the phase times and `%{num_connects}` as curl does.

## Context

Found while doing BL-6097 (2026-11-28, Windows, real curl 8.22.0 Schannel, `Record-CurlExchange.ps1`, `-w "%{exitcode}|%{time_pretransfer}|%{time_posttransfer}|%{time_starttransfer}|%{time_total}"`). `curl -s wss://127.0.0.1:<port>/x` against a server answering plain text (exit 35) prints pretransfer, posttransfer and starttransfer equal to a total of about 1 s and `num_connects` 1. Curl prints 0 for every time and `num_connects` 0, because the failure leaves no report (ADR-1476, ADR-1479 stamp only exits 5, 6, 7 and 28). Measure `time_connect`, `time_appconnect` and exit 60 too.

## Acceptance criteria

- [x] `wss` and `ftps` handshakes failing with exit 35 and 60 report the times and `num_connects` as measured from real curl.
- [x] A focused unit test in the fixed library's `.UnitTests` project pins the behaviour (ADR-0482).
- [x] `Measure-CodeQuality.ps1` reports no member this task changes or adds outside a gate.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- Measured, real curl 8.22.0 Schannel (`-w` of exitcode, num_connects, every time, remote_ip and ports; the server delays 400 ms): `wss`, `ftps`, `https` exit 35 and 60, `gophers` 35, `imaps` 60 all give num_connects 1, real namelookup and connect times, appconnect 0, pretransfer = posttransfer = starttransfer = total, remote_ip empty, ports -1. Before the fix Curl printed 0 for all of these on the non-HTTP schemes; after it, Curl matches on every case above.
- Plan: the connector's failed result already carries the connect timings, so the fix is in the engine only. `ConnectionEndPointRecorder.RecordFailedHandshake` (new `.FailedHandshake.cs`) counts the connection and keeps its timings; `EndPointReportingProtocolHandler` reports them and stamps the phases (ADR-1493).
- `touches` widened to `EndPointRecordingConnector.cs`, `ConnectionEndPointRecorder.cs` and `ConnectionEndPointRecorder.FailedHandshake.cs`: the handler alone never sees the connect's timings. No other task in Doing on `origin/work/dark-factory` names them.
- `Measure-CodeQuality.ps1 -Library Curl.Engine.UnitLibrary`: 0 failing members. Fast tests: all 115 test assemblies passed.
- The behaviour comes from the engine, not from the platform's TLS text, and the tests use fakes, so it is the same on Linux and macOS.

## Log

- 2026-11-28: Created.
- 2026-11-28: Backlog -> Doing. Criteria at claim: 80f02ddd 48cc034b d08bff81 3d836d5e.
- 2026-11-28: Doing -> Done. A non-HTTP transfer whose TLS handshake fails (exit 35 or 60) reports num_connects 1, its connect times and the elapsed phase times, as curl does
