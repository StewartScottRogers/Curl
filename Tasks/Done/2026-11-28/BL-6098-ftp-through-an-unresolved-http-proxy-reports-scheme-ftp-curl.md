---
id: BL-6098
title: ftp through an unresolved HTTP proxy reports %{scheme} ftp; curl reports http
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Engine.UnitLibrary/RoutingFtpProtocolHandler.cs, Curl.Engine.UnitLibrary/TransferInfoFromReport.Scheme.cs, Curl.Engine.UnitTests/RoutingFtpProtocolHandlerSchemeTests.cs, Curl.Protocol.Abstractions.UnitLibrary/TransferResult.cs]
requirement: none
created: 2026-11-28
completed: 2026-11-28
---
# BL-6098 — ftp through an unresolved HTTP proxy reports %{scheme} ftp; curl reports http

## Goal

An `ftp` URL sent through an HTTP proxy that cannot be resolved reports `%{scheme}` as `http`, as curl does.

## Context

Found while doing BL-6041 (2026-11-28, Windows, real curl 8.22.0 Schannel):
`-s -x http://nonexistent.invalid:1 -w "%{exitcode}|%{scheme}" ftp://example.test/` prints
`5|http` from real curl and `5|ftp` from Curl. `RoutingFtpProtocolHandler` hands such a
transfer to the HTTP handler; `TransferInfoFromReport.Scheme.cs` picks the scheme. Name the
test file in `touches` anew if the fix lands elsewhere.

## Acceptance criteria

- [x] The command line above prints `5|http`, matching real curl.
- [x] A focused unit test in `Curl.Engine.UnitTests` pins the behaviour (ADR-0482).
- [x] `Measure-CodeQuality.ps1` reports no member this task changes or adds outside a gate.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- Added `Curl.Protocol.Abstractions.UnitLibrary/TransferResult.cs` to `touches`: only the router
  knows a transfer was forwarded, and a failed connect may have no report, so the result carries
  it (`ConnectionScheme`, ADR-1485). No other task in Doing (BL-6094) names that file.
- Measured (real curl 8.22.0 Schannel): forwarded `ftp` prints `http` when the proxy answers,
  refuses (`7|http`) or cannot be resolved (`5|http`); `-p`, SOCKS and `ftps` keep the URL's.
- Found beside it and filed: an HTTPS proxy prints `https` (BL-6126); curl does not follow a
  redirect answered to a forwarded `ftp` transfer, Curl does (BL-6127).
- Verified: Curl prints `5|http` for the command line; solution build clean; fast tests exit 0;
  Measure-CodeQuality for Engine and Protocol.Abstractions 100% line and branch, 0 failing members.

## Log

- 2026-11-28: Created.
- 2026-11-28: Backlog -> Doing. Criteria at claim: e71714e0 31332653 d08bff81 3d836d5e.
- 2026-11-28: Doing -> Done. A forwarded ftp transfer reports %{scheme} http, as curl does, even through an unresolved proxy
