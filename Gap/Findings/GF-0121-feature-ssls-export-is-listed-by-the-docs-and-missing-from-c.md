---
id: GF-0121
title: Feature SSLS-EXPORT is listed by the docs and missing from Curl's Features line on Windows
area: features
platform: windows
key: features:ssls-export-missing
severity: High
status: closed
scope: target
introduced-in:
opened: 2026-12-03_1440
closed: 2026-12-06_1744
regression: true
items: [features:SSLS-EXPORT]
touches: []
task: BL-6338
tasks: [BL-6338]
---
# GF-0121 - Feature SSLS-EXPORT is listed by the docs and missing from Curl's Features line on Windows

## Summary

Curl differs from upstream curl in features: Feature SSLS-EXPORT is listed by the docs and missing from Curl's Features line on Windows.

## Evidence

features:SSLS-EXPORT: expected listed (docs fallback, reference null), actual not listed, from the curl -V Features: line. Reproduce: powershell -NoProfile -File Gap/Tools/Measure-VersionGap.ps1 -OutDirectory $env:TEMP/gap-features

## Suggestion

No Curl change is indicated on Windows. Explained by ADR-0519 (SSLS-EXPORT is off on Windows, where the Schannel build refuses --ssl-sessions, ADR-0397) and by ADR-0018, whose Git reference Features line does not list it. Linux and macOS list it already. Re-measure Windows against the Git reference before filing a task.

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
- 2026-12-03_1554: Filed BL-6338.
- 2026-12-03_1618: Closed: run 2026-12-03_1618 measured every item as match or excluded on windows.
- 2026-12-06_1618: Reopened as a regression: run 2026-12-06_1618 measured features:SSLS-EXPORT as gap again on windows.
- 2026-12-06_1744: Closed: run 2026-12-06_1744 measured every item as match or excluded on windows.
