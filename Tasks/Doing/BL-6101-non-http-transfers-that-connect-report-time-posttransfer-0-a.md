---
id: BL-6101
title: non-HTTP transfers that connect report time_posttransfer 0, and a refused ws upgrade no time_starttransfer
priority: Low
assignee: Claude
pipeline: feature
depends-on: [BL-6097]
touches: [Curl.Engine.UnitLibrary/EndPointReportingProtocolHandler.cs, Curl.Engine.UnitTests/EndPointReportingProtocolHandlerTimingsTests.cs, Curl.Original.Protocol.Ws.UnitLibrary/WsProtocolHandler.cs, Curl.Original.Protocol.Ws.UnitTests/WsUpgradeFailureTimingTests.cs]
requirement: none
created: 2026-11-28
completed:
---
# BL-6101 — non-HTTP transfers that connect report time_posttransfer 0, and a refused ws upgrade no time_starttransfer

## Goal

A non-HTTP transfer of curl's own that connects reports `%{time_posttransfer}`, and a refused `ws` upgrade `%{time_starttransfer}`, as curl does.

## Context

Found while doing BL-6097 (2026-11-28, Windows, real curl 8.22.0 Schannel, `Record-CurlExchange.ps1`, `-w "%{exitcode}|%{time_pretransfer}|%{time_posttransfer}|%{time_starttransfer}|%{time_total}"`). `dict` ended by `-m 1` after connecting prints posttransfer equal to pretransfer and starttransfer 0; a `ws` upgrade answered `200` (exit 22) prints pretransfer 0.001337, posttransfer 0.001337, starttransfer 0.033004, total 0.033113. Curl prints posttransfer 0 and, for the `ws` case, starttransfer 0 and pretransfer equal to the total. `PhaseTimingsOf` passes no `RequestSent`. Measure a successful transfer of each scheme before changing it.

## Acceptance criteria

- [ ] `%{time_posttransfer}` of a connected `dict` and `ws` transfer, successful and failed, matches the measured real curl.
- [ ] A `ws` upgrade answered 200 reports pretransfer and starttransfer as measured.
- [ ] A focused unit test in the fixed library's `.UnitTests` project pins the behaviour (ADR-0482).
- [ ] `Measure-CodeQuality.ps1` reports no member this task changes or adds outside a gate.
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-28: Created.
- 2026-11-28: Backlog -> Doing. Criteria at claim: 9189f635 569c6544 48cc034b d08bff81 3d836d5e.
