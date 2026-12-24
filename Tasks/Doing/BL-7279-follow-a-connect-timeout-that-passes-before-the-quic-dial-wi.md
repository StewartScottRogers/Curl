---
id: BL-7279
title: Follow a connect timeout that passes before the QUIC dial with curl's Trying and Failed to connect lines
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.ConnectTimeout.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7279 — Follow a connect timeout that passes before the QUIC dial with curl's Trying and Failed to connect lines

## Goal

A `--connect-timeout` that passes before the QUIC dial starts gives curl's `-v` lines.

## Context

Measured by BL-7130 on Windows, 2026-12-23, `--http3-only -sSv -k --connect-timeout 0.001`: curl prints `Trying`, `Connection timeout after 1 ms`, `Failed to connect to ... after 1 ms: Timeout was reached`. Curl prints only `Connection timeout after 25 ms`. Read, not measured: the connector ends it before `QuicDialer` is reached.

## Acceptance criteria

- [ ] A unit test pins the lines for a limit spent before the dial.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 5b083085 c271975f.
