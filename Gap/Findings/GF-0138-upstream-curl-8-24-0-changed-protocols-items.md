---
id: GF-0138
title: Upstream curl 8.24.0 changed protocols items
area: protocols
platform: windows
key: protocols:newest
severity: High
status: closed
scope: target
introduced-in: 8.24.0
opened: 2026-12-15_0237
closed: 2026-12-16_1923
regression: false
items: [protocols:mqtts]
touches: []
task:
tasks: []
---
# GF-0138 - Upstream curl 8.24.0 changed protocols items

## Summary

Upstream curl 8.24.0 added, changed or removed protocols items since 8.23.0.

## Evidence

- protocols:mqtts: added in 8.24.0.

## Suggestion

Bring these items to Curl when the target moves to 8.24.0.

## Measurements

- 2026-12-16_1923: 0 of 1 items are gaps.
- 2026-12-17_1320: 0 of 1 items are gaps.
- 2026-12-18_1134: 0 of 1 items are gaps.
- 2026-12-18_2049: 0 of 1 items are gaps.
- 2026-12-28_2044: 0 of 1 items are gaps.
- 2026-12-31_0906: 0 of 1 items are gaps.

## Log

- 2026-12-15_0237: Opened from the release diff 8.23.0 to 8.24.0.
- 2026-12-16_1923: Closed: run 2026-12-16_1923 measured every item as match or excluded on windows.
