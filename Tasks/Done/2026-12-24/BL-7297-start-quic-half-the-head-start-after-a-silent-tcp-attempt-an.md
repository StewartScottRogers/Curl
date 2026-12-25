---
id: BL-7297
title: Start QUIC half the head start after a silent TCP attempt an --alt-svc entry puts first
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary, Transfer/Networking/Curl.Networking.UnitLibrary]
requirement: none
created: 2026-12-24
completed: 2026-12-24
---
# BL-7297 — Start QUIC half the head start after a silent TCP attempt an --alt-svc entry puts first

## Goal

A race an `--alt-svc` entry starts with TCP starts QUIC when curl does.

## Context

Measured by BL-7280 on 2026-12-23 with curl 8.24.0 on Windows: with an h1 or h2 alt-svc entry and a TCP server that answers nothing, curl writes `h1 has not seen any data after 100ms, starting h3`. Curl waits the whole 200 ms happy-eyeballs timeout (`RaceTcpAgainstQuicAsync`). ADR-1852 made the QUIC-first race do this through `QuicConnectProgress`.

## Acceptance criteria

- [x] Measured again with curl 8.24.0, including what counts as TCP data.
- [x] A unit test pins the start of QUIC beside a silent TCP attempt.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Measured 8.24.0 on Windows again: a silent TCP server gives 'has not seen any data after 100ms' at about 100 ms; any byte before 100 ms (one is enough) gives 'inconclusive after 200' at 200 ms.
- Fix: TcpConnectProgress (Abstractions), FirstByteReportingConnection (Networking), UntilQuicMayStartAsync (Http). No ADR: it matches the measurement. touches widened to the two other libraries.
- Checked: Http 3461 passed 44 skipped; Networking 7125 passed 39 skipped; Abstractions 2169 passed 14 skipped; Conformance 4713 passed 1 skipped; new tests pass on Linux; the new HTTP test hangs on the old race; built curl matches 8.24.0 in all four measured cases; gate failures (Networking 8, Abstractions 21, Http 4) are all in members this task did not change.

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 98e33dcf 4b4857c7 c271975f.
- 2026-12-24: Doing -> Done. CI run 51616771716 passed
