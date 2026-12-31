---
id: GF-0137
title: Upstream curl 8.24.0 changed options items
area: options
platform: windows
key: options:newest
severity: Medium
status: closed
scope: target
introduced-in: 8.24.0
opened: 2026-12-15_0237
closed: 2026-12-16_1923
regression: false
items: [options:--dump-header, options:--show-headers, options:--time-cond]
touches: []
task:
tasks: []
---
# GF-0137 - Upstream curl 8.24.0 changed options items

## Summary

Upstream curl 8.24.0 added, changed or removed options items since 8.23.0.

## Evidence

- options:--dump-header: changed in 8.24.0.
- options:--show-headers: changed in 8.24.0.
- options:--time-cond: changed in 8.24.0.

## Suggestion

Bring these items to Curl when the target moves to 8.24.0.

## Measurements

- 2026-12-16_1923: 0 of 3 items are gaps.
- 2026-12-17_1320: 0 of 3 items are gaps.
- 2026-12-18_1134: 0 of 3 items are gaps.
- 2026-12-18_2049: 0 of 3 items are gaps.
- 2026-12-28_2044: 0 of 3 items are gaps.
- 2026-12-31_0906: 0 of 3 items are gaps.

## Log

- 2026-12-15_0237: Opened from the release diff 8.23.0 to 8.24.0.
- 2026-12-16_1923: Closed: run 2026-12-16_1923 measured every item as match or excluded on windows.
