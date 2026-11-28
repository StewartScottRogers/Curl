---
id: BL-6099
title: ftp: a transfer that connects then fails before the data transfer reports phase times of 0; curl reports the total
priority: Low
assignee: Claude
pipeline: feature
depends-on: [BL-6097]
touches: [Curl.Original.Protocol.Ftp.UnitLibrary/FtpSession.cs, Curl.Original.Protocol.Ftp.UnitLibrary/FtpProtocolHandler.cs, Curl.Original.Protocol.Ftp.UnitTests/FtpFailedTransferTimingTests.cs, Curl.Engine.UnitLibrary/EndPointReportingProtocolHandler.cs, Curl.Engine.UnitTests/EndPointReportingProtocolHandlerConnectFailureTimingTests.cs]
requirement: none
created: 2026-11-28
completed:
---
# BL-6099 — ftp: a transfer that connects then fails before the data transfer reports phase times of 0; curl reports the total

## Goal

An `ftp` transfer that fails after connecting and before its data transfer reports `%{time_pretransfer}`, `%{time_posttransfer}` and `%{time_starttransfer}` as curl does.

## Context

Found while doing BL-6097 (2026-11-28, Windows, real curl 8.22.0 Schannel, `Record-CurlExchange.ps1`, `-w "%{exitcode}|%{time_pretransfer}|%{time_posttransfer}|%{time_starttransfer}|%{time_total}"`). Real curl prints all three equal to the total for a refused password (exit 67), a 500 greeting (8), a refused RETR (78) and `-m 1` on a stalled USER or greeting (28). Curl prints 0 for all three on 67 and 8; on the `-m` case it prints pretransfer equal to the total and the other two 0. `FtpSession.TimingsAt` stamps the handler's own timings.

## Acceptance criteria

- [ ] The exit 67, 8, 78 and 28 cases above report the three times as measured from real curl.
- [ ] A focused unit test in the fixed library's `.UnitTests` project pins the behaviour (ADR-0482).
- [ ] `Measure-CodeQuality.ps1` reports no member this task changes or adds outside a gate.
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-28: Created.
- 2026-11-28: Backlog -> Doing. Criteria at claim: eee72959 48cc034b d08bff81 3d836d5e.
