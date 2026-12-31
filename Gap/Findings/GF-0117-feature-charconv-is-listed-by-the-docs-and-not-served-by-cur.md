---
id: GF-0117
title: Feature CharConv is listed by the docs and not served by Curl
area: features
platform: windows
key: features:charconv-missing
severity: High
status: closed
scope: target
introduced-in:
opened: 2026-12-03_1440
closed: 2026-12-06_1744
regression: true
items: [features:CharConv]
touches: [Curl.CharConv.UnitLibrary, Curl.CharConv.UnitTests, Curl.Cli.UnitLibrary, Curl.Cli.UnitTests]
task: BL-6334
tasks: [BL-6334]
---
# GF-0117 - Feature CharConv is listed by the docs and not served by Curl

## Summary

Curl differs from upstream curl in features: Feature CharConv is listed by the docs and not served by Curl.

## Evidence

features:CharConv: expected listed (docs fallback, reference null), actual not listed, from the curl -V Features: line. Reproduce: powershell -NoProfile -File Gap/Tools/Measure-VersionGap.ps1 -OutDirectory $env:TEMP/gap-features

## Suggestion

Explained by ADR-0021: CharConv is EBCDIC host conversion and Curl runs only on ASCII hosts. To list it, hand-build the ASCII and EBCDIC conversion in a new Curl.CharConv.UnitLibrary with its Curl.CharConv.UnitTests, use it where the protocols convert text, then add CharConv to CurlVersionText.FeaturesLine and WindowsFeaturesLine in Curl.Cli.UnitLibrary.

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
- 2026-12-03_1554: Filed BL-6334.
- 2026-12-03_1618: Closed: run 2026-12-03_1618 measured every item as match or excluded on windows.
- 2026-12-06_1618: Reopened as a regression: run 2026-12-06_1618 measured features:CharConv as gap again on windows.
- 2026-12-06_1744: Closed: run 2026-12-06_1744 measured every item as match or excluded on windows.
