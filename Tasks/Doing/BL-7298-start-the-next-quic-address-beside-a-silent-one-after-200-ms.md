---
id: BL-7298
title: Start the next QUIC address beside a silent one after 200 ms
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary]
requirement: none
created: 2026-12-24
completed:
---
# BL-7298 — Start the next QUIC address beside a silent one after 200 ms

## Goal

Over HTTP/3 a silent first address no longer makes the user wait for its handshake to time out.

## Context

Measured by BL-7280 on 2026-12-23 with curl 8.24.0 on Windows: `--http3-only --connect-timeout 1` to a name whose two addresses are both silent; curl dials the second 200 ms after the first, beside it. `QuicDialer.DialAsync` tries addresses one after another and stops at the first that times out, so a host whose IPv6 drops UDP costs 10 s and then fails although its IPv4 works.

## Acceptance criteria

- [ ] Measured with curl 8.24.0 for a silent first address and a working second one.
- [ ] Unit tests pin the second dial's start, either address winning, the loser being closed, and all failing.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 2c280256 cf3f096f c271975f.
