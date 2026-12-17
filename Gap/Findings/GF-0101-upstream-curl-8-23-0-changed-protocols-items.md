---
id: GF-0101
title: Upstream curl 8.23.0 changed protocols items
area: protocols
platform: windows
key: protocols:newest
severity: Low
status: open
scope: target
introduced-in: 8.23.0
opened: 2026-12-02_1608
closed:
regression: false
items: [protocols:smb, protocols:smbs]
touches: []
task: BL-6254
tasks: [BL-6254]
---
# GF-0101 - Upstream curl 8.23.0 changed protocols items

## Summary

Upstream curl 8.23.0 added, changed or removed protocols items since 8.22.0.

## Evidence

- protocols:smb: removed in 8.23.0.
- protocols:smbs: removed in 8.23.0.

## Suggestion

Bring these items to Curl when the target moves to 8.23.0.

## Measurements

- 2026-12-02_1655: 0 of 2 items are gaps. 2 not in this run's measurement.
- 2026-12-03_1440: 0 of 2 items are gaps. 2 not in this run's measurement.
- 2026-12-03_1618: 0 of 2 items are gaps. 2 not in this run's measurement.
- 2026-12-03_1909: 0 of 2 items are gaps. 2 not in this run's measurement.
- 2026-12-03_2150: 0 of 2 items are gaps. 2 not in this run's measurement.
- 2026-12-06_1618: 0 of 2 items are gaps. 2 not in this run's measurement.
- 2026-12-06_1744: 0 of 2 items are gaps. 2 not in this run's measurement.
- 2026-12-11_1627: 0 of 2 items are gaps. 2 not in this run's measurement.
- 2026-12-11_1826: 0 of 2 items are gaps. 2 not in this run's measurement.
- 2026-12-16_1923: 0 of 2 items are gaps. 2 not in this run's measurement.
- 2026-12-17_1320: 0 of 2 items are gaps. 2 not in this run's measurement.

## Log

- 2026-12-02_1608: Opened from the release diff 8.22.0 to 8.23.0.
- 2026-12-02: Scope newest -> target: ADR-1528 moves the targeted version to 8.23.0 (BL-6194). Curl's side is BL-6189 (smb and smbs leave curl's protocol set) and BL-6190 (SMB re-homed as an extended protocol), both Done.
- 2026-12-02_1821: Filed BL-6254.
