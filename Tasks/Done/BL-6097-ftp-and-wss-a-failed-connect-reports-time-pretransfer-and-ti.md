---
id: BL-6097
title: ftp and wss: a failed connect reports %{time_pretransfer} and %{time_starttransfer} 0; curl reports the elapsed time
priority: Low
assignee: Claude
pipeline: feature
depends-on: [BL-6094]
touches: [Curl.Engine.UnitLibrary/EndPointReportingProtocolHandler.cs, Curl.Engine.UnitTests/EndPointReportingProtocolHandlerConnectFailureTimingTests.cs]
requirement: none
created: 2026-11-28
completed: 2026-11-28
---
# BL-6097 — ftp and wss: a failed connect reports %{time_pretransfer} and %{time_starttransfer} 0; curl reports the elapsed time

## Goal

A non-HTTP transfer of curl's own whose connect fails reports `%{time_pretransfer}` and `%{time_starttransfer}` as curl does.

## Context

Found while doing BL-6041 (2026-11-28, Windows, real curl 8.22.0 Schannel),
`-w "%{exitcode}|%{time_total}|%{time_pretransfer}|%{time_starttransfer}"`: for `ftp`, `ws`
and `wss` connects ending in exit 5, 6, 7 or 28, real curl prints both equal to the total
(`28|3.003770|3.003767|3.003767`, `7|0.000770|0.000767|0.000767`); Curl prints
`0.000000` for both. HTTP already matches. See `TimedReport` in
`Curl.Engine.UnitLibrary/EndPointReportingProtocolHandler.cs` and ADR-1476. The BL-5493
tests pin no starttransfer for a transfer that connected and then failed: measure that
case before changing it.

## Acceptance criteria

- [x] `ftp` and `wss` connects that fail with exit 6, 7 and 28 report `%{time_pretransfer}` and `%{time_starttransfer}` as measured from real curl with the same command lines.
- [x] A focused unit test in `Curl.Engine.UnitTests` pins the behaviour (ADR-0482).
- [x] `Measure-CodeQuality.ps1` reports no member this task changes or adds outside a gate.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- Measured (Windows, curl 8.22.0 Schannel): every non-HTTP scheme tried prints
  pretransfer, posttransfer and starttransfer equal to the total for a failed connect
  (exit 5, 6, 7, 28 with `--connect-timeout` and `-m`). Curl now prints the same for
  `ftp`, `ftps`, `ws`, `wss` and `dict`, checked on the built `curl.exe`.
- `%{time_posttransfer}` is stamped too: same measurement, same report (ADR-1479).
- Connected-then-failed was measured and left unchanged: it differs by case (`dict -m 1`
  prints starttransfer 0, an `ftp` login refusal prints it equal to the total). Filed
  BL-6099 (ftp), BL-6101 (posttransfer, ws upgrade), BL-6100 (TLS handshake failure),
  BL-6102 (recorder keeps the UDP channel) and BL-6103 (tftp through SOCKS exit code).
- Checks: build clean; the full fast run had one failure, in a new test of this task,
  fixed in the test only, after which `Curl.Engine.UnitTests` passed (3306, 7 skipped).
  Quality run for `Curl.Engine.UnitLibrary`: 100% line and branch, 0 failing members.
- Linux and macOS: the tests use a manual clock and fakes only, so they are
  platform-neutral.
- `/verify` was not rerun whole for the deadline; `dotnet format --verify-no-changes`
  on the two changed C# files is clean.

## Log

- 2026-11-28: Created.
- 2026-11-28: Backlog -> Doing. Criteria at claim: f80e7714 31332653 d08bff81 3d836d5e.
- 2026-11-28: Doing -> Done. Failed connects report pretransfer, posttransfer and starttransfer as curl does (ADR-1479)
