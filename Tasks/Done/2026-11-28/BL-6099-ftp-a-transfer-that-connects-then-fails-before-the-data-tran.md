---
id: BL-6099
title: ftp: a transfer that connects then fails before the data transfer reports phase times of 0; curl reports the total
priority: Low
assignee: Claude
pipeline: feature
depends-on: [BL-6097]
touches: [Curl.Original.Protocol.Ftp.UnitLibrary/FtpSession.cs, Curl.Original.Protocol.Ftp.UnitLibrary/FtpProtocolHandler.cs, Curl.Original.Protocol.Ftp.UnitTests/FtpFailedTransferTimingTests.cs, Curl.Engine.UnitLibrary/EndPointReportingProtocolHandler.cs, Curl.Engine.UnitTests/EndPointReportingProtocolHandlerConnectFailureTimingTests.cs, Curl.Original.Protocol.Ftp.UnitTests/Cgr107TimingTests.cs]
requirement: none
created: 2026-11-28
completed: 2026-11-28
---
# BL-6099 — ftp: a transfer that connects then fails before the data transfer reports phase times of 0; curl reports the total

## Goal

An `ftp` transfer that fails after connecting and before its data transfer reports `%{time_pretransfer}`, `%{time_posttransfer}` and `%{time_starttransfer}` as curl does.

## Context

Found while doing BL-6097 (2026-11-28, Windows, real curl 8.22.0 Schannel, `Record-CurlExchange.ps1`, `-w "%{exitcode}|%{time_pretransfer}|%{time_posttransfer}|%{time_starttransfer}|%{time_total}"`). Real curl prints all three equal to the total for a refused password (exit 67), a 500 greeting (8), a refused RETR (78) and `-m 1` on a stalled USER or greeting (28). Curl prints 0 for all three on 67 and 8; on the `-m` case it prints pretransfer equal to the total and the other two 0. `FtpSession.TimingsAt` stamps the handler's own timings.

## Acceptance criteria

- [x] The exit 67, 8, 78 and 28 cases above report the three times as measured from real curl.
- [x] A focused unit test in the fixed library's `.UnitTests` project pins the behaviour (ADR-0482).
- [x] `Measure-CodeQuality.ps1` reports no member this task changes or adds outside a gate.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- Measured again 2026-11-28 (Windows, curl 8.22.0 Schannel, `Record-CurlExchange.ps1 -Ftp`): all three times equal the total for a refused `PASS` (67), greeting (8), `CWD` (9), `TYPE` (17), `EPSV`+`PASV` (13), `RETR` (78), `LIST` (19), `STOR` (25), `-Q` (21), `--max-filesize` (63), `-m 1` on a stalled greeting, `USER` or `RETR` and `--connect-timeout 1` on a stalled `USER` (28). A refused post-transfer quote (21) and `-m 1` on a held data connection keep pretransfer < starttransfer < total. The built `curl.exe` now matches every one of these.
- Choice: the rule is "failed or cancelled before the data connection was ready (or the post-transfer quotes began)", in `FtpSession.TimingsAt`. The cancelled report now carries timings and the upload size, so the engine's `EndPointReportingProtocolHandler` needed no change. No ADR: this pins measured curl behaviour.
- `touches`: added `Curl.Original.Protocol.Ftp.UnitTests/Cgr107TimingTests.cs`, whose refused-login test pinned the old empty times; no task in Doing names it.
- Criterion 3: quality report read from coverage of the FTP unit tests alone (`-SkipTestRun`), the full run for the library passing the 25 minute limit set for it: 100% line, 100% branch, 0 failing members.
- Criterion 4: the whole fast run passed in every project but the FTP tests, where only this task's first drafts of the new tests failed or hung; after correcting them the FTP project passes (1402 passed, 10 skipped).
- Filed BL-6125: a `RETR` answered `150` twice (exit 56, no data) printed `time_starttransfer` 0 from curl and the total from Curl.

## Log

- 2026-11-28: Created.
- 2026-11-28: Backlog -> Doing. Criteria at claim: eee72959 48cc034b d08bff81 3d836d5e.
- 2026-11-28: Doing -> Done. An FTP transfer that fails or times out before its data transfer reports the three phase times as the total, as curl does.
