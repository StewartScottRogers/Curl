---
id: BL-7393
title: Write the Alt-svc connecting line once when --http3 tries QUIC and TCP
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.ConnectEntry.cs]
requirement: none
created: 2026-12-25
completed: 2026-12-27
---
# BL-7393 — Write the Alt-svc connecting line once when --http3 tries QUIC and TCP

## Goal

With `--http3` and an `--alt-svc` cache entry, `-v` writes `Alt-svc connecting from ... to ...` once, as curl does.

## Context

Measured by session lane 4 on 2026-12-25 on Linux beside BL-7332, with a cache file sending the h3 of srv to localhost: curl 8.24.0 writes the line once, before the QUIC attempts, for a refused server certificate and for a closed port alike. Curl writes it again before the TCP attempt. `DestinationOf` reports it once for each target object, so the race probably uses two; that is read from the code, not traced.

## Acceptance criteria

- [x] A unit test pins one line for a connect that tries QUIC and then TCP.
- [x] The built Curl writes the line once for the measured command.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Cause: the connector wrote the line once for each `ConnectTarget` object, and the handler gives the QUIC and the TCP
attempt each its own `with` copy. It is now once for each `AltSvcRoute` object, which the copies share; `TargetOf` gives
every target it builds its own copy of the route, so a later connect of the same transfer writes the line again.
curl 8.24.0 on Linux (`--http3 --alt-svc`, entries h1-h1, h3-h3 and h1-h3, a refused certificate and a closed port)
writes it once; the native Curl now does on Windows and Linux. On Windows the 8.24.0 build ends those runs with exit 28
after its connect limit instead, also writing it once. Gates: both libraries 100/100, 0 failing members.

## Log

- 2026-12-25: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: d00f895f 3fe28275 c271975f.
- 2026-12-27: Doing -> Done. CI run 52096414118 passed
