---
id: GF-0118
title: Feature Debug is listed by the docs and not by Curl, which ships a release build
area: features
platform: windows
key: features:debug-missing
severity: High
status: closed
scope: target
introduced-in:
opened: 2026-12-03_1440
closed: 2026-12-06_1744
regression: true
items: [features:Debug]
touches: []
task: BL-6335
tasks: [BL-6335]
---
# GF-0118 - Feature Debug is listed by the docs and not by Curl, which ships a release build

## Summary

Curl differs from upstream curl in features: Feature Debug is listed by the docs and not by Curl, which ships a release build.

## Evidence

features:Debug: expected listed (docs fallback, reference null), actual not listed, from the curl -V Features: line. Reproduce: powershell -NoProfile -File Gap/Tools/Measure-VersionGap.ps1 -OutDirectory $env:TEMP/gap-features

## Suggestion

No Curl change is indicated. Explained by ADR-0021 (a debug build of libcurl; Curl ships one release build) and ADR-0420 (Debug stays off). Measure-VersionGap.ps1's header excludes Debug as debug-build-only when a matched reference exists (BL-2128); this run had no reference, so the docs count it. Re-measure Windows against the Git reference before filing a task.

## Measurements

- 2026-12-03_1440: 1 of 1 items are gaps.
- 2026-12-03_1618: 0 of 1 items are gaps.
- 2026-12-03_1909: 0 of 1 items are gaps.
- 2026-12-03_2150: 0 of 1 items are gaps.
- 2026-12-06_1618: 1 of 1 items are gaps.
- 2026-12-06_1744: 0 of 1 items are gaps.
- 2026-12-11_1627: 0 of 1 items are gaps.
- 2026-12-11_1826: 0 of 1 items are gaps.
- 2026-12-16_1923: 0 of 1 items are gaps.
- 2026-12-17_1320: 0 of 1 items are gaps.
- 2026-12-18_1134: 0 of 1 items are gaps.
- 2026-12-18_2049: 0 of 1 items are gaps.
- 2026-12-28_2044: 0 of 1 items are gaps.
- 2026-12-31_0906: 0 of 1 items are gaps.

## Log

- 2026-12-03_1440: Opened by gap-features.
- 2026-12-03_1554: Filed BL-6335.
- 2026-12-03_1618: Closed: run 2026-12-03_1618 measured every item as match or excluded on windows.
- 2026-12-06_1618: Reopened as a regression: run 2026-12-06_1618 measured features:Debug as gap again on windows.
- 2026-12-06_1744: Closed: run 2026-12-06_1744 measured every item as match or excluded on windows.
