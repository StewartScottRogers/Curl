---
id: BL-7297
title: Start QUIC half the head start after a silent TCP attempt an --alt-svc entry puts first
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary]
requirement: none
created: 2026-12-24
completed:
---
# BL-7297 — Start QUIC half the head start after a silent TCP attempt an --alt-svc entry puts first

## Goal

A race an `--alt-svc` entry starts with TCP starts QUIC when curl does.

## Context

Measured by BL-7280 on 2026-12-23 with curl 8.24.0 on Windows: with an h1 or h2 alt-svc entry and a TCP server that answers nothing, curl writes `h1 has not seen any data after 100ms, starting h3`. Curl waits the whole 200 ms happy-eyeballs timeout (`RaceTcpAgainstQuicAsync`). ADR-1852 made the QUIC-first race do this through `QuicConnectProgress`.

## Acceptance criteria

- [ ] Measured again with curl 8.24.0, including what counts as TCP data.
- [ ] A unit test pins the start of QUIC beside a silent TCP attempt.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 98e33dcf 4b4857c7 c271975f.
