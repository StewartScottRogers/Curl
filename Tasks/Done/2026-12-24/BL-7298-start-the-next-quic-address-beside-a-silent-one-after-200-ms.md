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
completed: 2026-12-24
---
# BL-7298 — Start the next QUIC address beside a silent one after 200 ms

## Goal

Over HTTP/3 a silent first address no longer makes the user wait for its handshake to time out.

## Context

Measured by BL-7280 on 2026-12-23 with curl 8.24.0 on Windows: `--http3-only --connect-timeout 1` to a name whose two addresses are both silent; curl dials the second 200 ms after the first, beside it. `QuicDialer.DialAsync` tries addresses one after another and stops at the first that times out, so a host whose IPv6 drops UDP costs 10 s and then fails although its IPv4 works.

## Acceptance criteria

- [x] Measured with curl 8.24.0 for a silent first address and a working second one.
- [x] Unit tests pin the second dial's start, either address winning, the loser being closed, and all failing.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Measured 8.24.0 on Windows (Caddy on 127.0.0.1, silent UDP sockets on 127.0.0.2/3): the next address starts --happy-eyeballs-timeout-ms (200) after the last; at once when the only running one fails; the first connection wins; a passed connect limit ends all. Both silent without a limit: each writes its handshake expiry, one 'Failed to connect', exit 55.
- Cause: QuicDialer tried addresses one after another. Fix: QuicAddressRace and QuicRaceReport. No ADR: it matches the measurement. Addresses keep the resolved order, as on the TCP path (curl tried ::1 first here).
- Checked: Networking 7080 passed 39 skipped; Conformance 4713 passed 1 skipped; Linux new race tests 6 passed; 3 dialer tests fail on the old code; built curl matches on Windows. 8 gate failures left in the library, all in members this task did not change. Commit: fix(http3): BL-7298.

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 2c280256 cf3f096f c271975f.
- 2026-12-24: Doing -> Done. CI run 51599527028 passed
