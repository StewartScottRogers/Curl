---
id: BL-6142
title: Send no Accept-Encoding under --compressed for an ftp URL forwarded through a proxy, as curl sends none
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Engine.UnitLibrary/EngineTransferSettings.cs, Curl.Engine.UnitLibrary/HttpRequestOptionsMapping.cs, Curl.Console/EasyOptionsFromCommandLine.cs, Curl.Console.UnitTests/FtpCompressedTests.cs]
requirement: none
created: 2026-11-29
completed:
---
# BL-6142 — Send no Accept-Encoding under --compressed for an ftp URL forwarded through a proxy, as curl sends none

## Goal

An `ftp` URL forwarded through an HTTP proxy under `--compressed` is requested with no `Accept-Encoding` header, as curl requests it.

## Context

Measured while doing BL-6127 (2026-11-29, Windows, real curl 8.22.0) with `Record-CurlExchange.ps1`: `-s -x http://127.0.0.1:PORT -H "X-A: 1" -e http://ref.test/ --compressed -d a=1 ftp://example.test/f` sends the same request from both except that Curl adds `Accept-Encoding: deflate, gzip, br, zstd` after `Accept`; curl sends none (`-H`, `-e` and `-d` are sent). curl's tool sets some HTTP options only for an `http` or `https` URL (ADR-1500); `EngineTransferSettings.IgnoresFollowLocation` does the same for `-L`. Measure `--tr-encoding` and `--raw` too, and whether a compressed response is then decoded.

## Acceptance criteria

- [ ] The command line above sends what real curl sends.
- [ ] A focused unit test in the fixed library's `.UnitTests` project pins the behaviour (ADR-0482).
- [ ] `Measure-CodeQuality.ps1` reports no member this task changes or adds outside a gate.
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: 64a08bc4 48cc034b d08bff81 3d836d5e.
