---
id: BL-6101
title: non-HTTP transfers that connect report time_posttransfer 0, and a refused ws upgrade no time_starttransfer
priority: Low
assignee: Claude
pipeline: feature
depends-on: [BL-6097]
touches: [Curl.Engine.UnitLibrary/EndPointReportingProtocolHandler.cs, Curl.Engine.UnitTests/EndPointReportingProtocolHandlerTimingsTests.cs, Curl.Original.Protocol.Ws.UnitLibrary/WsProtocolHandler.cs, Curl.Original.Protocol.Ws.UnitTests/WsUpgradeFailureTimingTests.cs, Curl.Engine.UnitTests/Ext097ReceiveTimingsTests.cs]
requirement: none
created: 2026-11-28
completed: 2026-11-29
---
# BL-6101 — non-HTTP transfers that connect report time_posttransfer 0, and a refused ws upgrade no time_starttransfer

## Goal

A non-HTTP transfer of curl's own that connects reports `%{time_posttransfer}`, and a refused `ws` upgrade `%{time_starttransfer}`, as curl does.

## Context

Found while doing BL-6097 (2026-11-28, Windows, real curl 8.22.0 Schannel, `Record-CurlExchange.ps1`, `-w "%{exitcode}|%{time_pretransfer}|%{time_posttransfer}|%{time_starttransfer}|%{time_total}"`). `dict` ended by `-m 1` after connecting prints posttransfer equal to pretransfer and starttransfer 0; a `ws` upgrade answered `200` (exit 22) prints pretransfer 0.001337, posttransfer 0.001337, starttransfer 0.033004, total 0.033113. Curl prints posttransfer 0 and, for the `ws` case, starttransfer 0 and pretransfer equal to the total. `PhaseTimingsOf` passes no `RequestSent`. Measure a successful transfer of each scheme before changing it.

## Acceptance criteria

- [x] `%{time_posttransfer}` of a connected `dict` and `ws` transfer, successful and failed, matches the measured real curl.
- [x] A `ws` upgrade answered 200 reports pretransfer and starttransfer as measured.
- [x] A focused unit test in the fixed library's `.UnitTests` project pins the behaviour (ADR-0482).
- [x] `Measure-CodeQuality.ps1` reports no member this task changes or adds outside a gate.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- Measured 2026-11-28/29, Windows, real curl 8.22.0, `Record-CurlExchange.ps1 -Script` with 300 ms pauses before replies: posttransfer equals pretransfer (to a few microseconds; an SMTP upload 0.6 ms later) for `dict` (ok, reset, `-m`), `ws` (accepted, 200, empty reply, bad frame, garbage reply, `-m` before and after the `101`), `gopher`, `mqtt`, `rtsp`, `ftp`, `imap`, `pop3` and `smtp`. `dict` and `ws` are ready just after the connect; `ws` starttransfer is when the reply head arrived (200 and 101), 0 with no accepted head. `ws -d` reports size_upload 0.
- Engine (`PhaseTimingsOf`): curl's own schemes now report posttransfer equal to pretransfer; `dict`, `ws` and `wss` with no timings of their own are ready once connected. Other schemes keep pretransfer at the end (BL-515); their handlers already time successful transfers.
- `WsProtocolHandler` stamps its own timings on every report made from a reply head (accepted or refused), so the Engine keeps them. Its `-d` upload size is therefore 0 as measured, where the Engine used to add the `-d` length.
- Checked with the built `curl.exe` against the same scripts: posttransfer matches in every `dict` and `ws` case, and the 200 case's pretransfer and starttransfer. Two starttransfer differences outside these criteria are filed as BL-6141.
- Added `Curl.Engine.UnitTests/Ext097ReceiveTimingsTests.cs` to `touches` (no other task in Doing names it): its "curl scheme stamps both at the end" test used `dict`, now `mqtt`.
- Quality (2026-11-29): both libraries 100% line and branch, 0 failing members. Fast tests: one failure (the Ext097 test above) in the full run; `Curl.Engine.UnitTests` rerun green after the fix, 3338 passed.
- The pipeline is `feature`; done directly without subagents to stay within the lane's cost cap.

## Log

- 2026-11-28: Created.
- 2026-11-28: Backlog -> Doing. Criteria at claim: 9189f635 569c6544 48cc034b d08bff81 3d836d5e.
- 2026-11-29: Doing -> Done. dict and ws report time_posttransfer as curl does, and a ws upgrade reply its pretransfer and starttransfer
