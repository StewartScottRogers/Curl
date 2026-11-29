---
id: BL-6127
title: Do not follow a redirect answered to a forwarded ftp transfer under -L, as curl does not
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Core.UnitLibrary/RedirectFollower.cs, Curl.Core.UnitTests/RedirectFollowerForwardedFtpTests.cs, Curl.Engine.UnitLibrary/RoutingFtpProtocolHandler.cs]
requirement: none
created: 2026-11-28
completed:
---
# BL-6127 — Do not follow a redirect answered to a forwarded ftp transfer under -L, as curl does not

## Goal

Under `-L`, a redirect answered to an `ftp` transfer forwarded through an HTTP proxy is not followed, as curl does not follow it.

## Context

Measured while doing BL-6098 (2026-11-28, Windows, real curl 8.22.0 Schannel) with `Record-CurlExchange.ps1`: `-s -L -x http://127.0.0.1:PORT -w "%{exitcode}|%{scheme}|%{url_effective}|%{response_code}" ftp://example.test/f` answered `302` with `Location: http://example.test/g` prints `0|http|ftp://example.test/f|302` after one request; Curl requests the target and prints `0|http|http://example.test/g|200`. With `--proto-redir =http` and `Location: ftp://example.test/g` curl prints the same `0|...|302`; Curl exits 1 with `1|ftp|ftp://example.test/g|302`. A redirect from an `http` URL to an `ftp` one through the proxy is followed by both. A forwarded result is marked by `TransferResult.ConnectionScheme` (ADR-1485).

## Acceptance criteria

- [ ] Both command lines above print what real curl prints and send one request.
- [ ] A focused unit test in the fixed library's `.UnitTests` project pins the behaviour (ADR-0482).
- [ ] `Measure-CodeQuality.ps1` reports no member this task changes or adds outside a gate.
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-28: Created.
- 2026-11-28: Backlog -> Doing. Criteria at claim: 5f0d3459 48cc034b d08bff81 3d836d5e.
