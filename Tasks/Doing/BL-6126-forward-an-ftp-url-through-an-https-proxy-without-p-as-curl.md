---
id: BL-6126
title: Forward an ftp URL through an HTTPS proxy without -p, as curl does, and report %{scheme} https
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Engine.UnitLibrary/RoutingFtpProtocolHandler.cs, Curl.Engine.UnitTests/RoutingFtpProtocolHandlerTests.cs, Curl.Engine.UnitTests/RoutingFtpProtocolHandlerSchemeTests.cs]
requirement: none
created: 2026-11-28
completed:
---
# BL-6126 — Forward an ftp URL through an HTTPS proxy without -p, as curl does, and report %{scheme} https

## Goal

An `ftp` URL sent through an HTTPS proxy without `-p` is performed as curl performs it, and reports `%{scheme}` as curl does.

## Context

Found while doing BL-6098 (2026-11-28, Windows, real curl 8.22.0 Schannel): `-s -x https://nonexistent.invalid:1 -w "%{exitcode}|%{scheme}" ftp://example.test/` prints `5|https` from real curl and `5|ftp` from Curl, so curl appears to forward it as HTTP. Measure the request curl sends to a TLS proxy with `Record-CurlExchange.ps1` first. `RoutingFtpProtocolHandler` forwards only `Http` and `Http10` proxies (ADR-0323, ADR-1485).

## Acceptance criteria

- [ ] The command line above prints `5|https`, matching real curl.
- [ ] The request Curl sends to an HTTPS proxy for an `ftp` URL without `-p` matches the one measured from real curl, which Notes records.
- [ ] A focused unit test in `Curl.Engine.UnitTests` pins the behaviour (ADR-0482).
- [ ] `Measure-CodeQuality.ps1` reports no member this task changes or adds outside a gate.
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-28: Created.
- 2026-11-28: Backlog -> Doing. Criteria at claim: 40304072 bc52a673 31332653 d08bff81 3d836d5e.
