---
id: BL-7280
title: --http3 against a silent server starts the TCP attempt while QUIC is still pending, as curl does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary]
requirement: none
created: 2026-12-23
completed:
---
# BL-7280 — --http3 against a silent server starts the TCP attempt while QUIC is still pending, as curl does

## Goal

`--http3` against a server that answers neither protocol orders its attempts as curl does.

## Context

Measured by BL-7130 on Windows, 2026-12-23, `--http3 -sSv -k --connect-timeout 1` to a UDP-only silent port: curl tries TCP while QUIC is pending (TCP refused after 102 ms, then the QUIC expiry and timeout lines; error is the TCP one). Curl printed the QUIC expiry and timeout first and only then the TCP `Trying`; same error and exit 28. Whether this shows only when the TCP port is closed was not measured.

## Acceptance criteria

- [ ] A unit test pins TCP starting before the QUIC connect has ended.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 114465d1 c271975f.
