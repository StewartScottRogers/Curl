---
id: BL-6100
title: wss and ftps: a failed TLS handshake reports time_total 0; curl reports the elapsed time and phase times
priority: Low
assignee: Claude
pipeline: feature
depends-on: [BL-6097]
touches: [Curl.Engine.UnitLibrary/EndPointReportingProtocolHandler.cs, Curl.Engine.UnitTests/EndPointReportingProtocolHandlerConnectFailureTimingTests.cs]
requirement: none
created: 2026-11-28
completed:
---
# BL-6100 — wss and ftps: a failed TLS handshake reports time_total 0; curl reports the elapsed time and phase times

## Goal

A non-HTTP transfer of curl's own whose TLS handshake fails reports `%{time_total}`, the phase times and `%{num_connects}` as curl does.

## Context

Found while doing BL-6097 (2026-11-28, Windows, real curl 8.22.0 Schannel, `Record-CurlExchange.ps1`, `-w "%{exitcode}|%{time_pretransfer}|%{time_posttransfer}|%{time_starttransfer}|%{time_total}"`). `curl -s wss://127.0.0.1:<port>/x` against a server answering plain text (exit 35) prints pretransfer, posttransfer and starttransfer equal to a total of about 1 s and `num_connects` 1. Curl prints 0 for every time and `num_connects` 0, because the failure leaves no report (ADR-1476, ADR-1479 stamp only exits 5, 6, 7 and 28). Measure `time_connect`, `time_appconnect` and exit 60 too.

## Acceptance criteria

- [ ] `wss` and `ftps` handshakes failing with exit 35 and 60 report the times and `num_connects` as measured from real curl.
- [ ] A focused unit test in the fixed library's `.UnitTests` project pins the behaviour (ADR-0482).
- [ ] `Measure-CodeQuality.ps1` reports no member this task changes or adds outside a gate.
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-28: Created.
- 2026-11-28: Backlog -> Doing. Criteria at claim: 80f02ddd 48cc034b d08bff81 3d836d5e.
