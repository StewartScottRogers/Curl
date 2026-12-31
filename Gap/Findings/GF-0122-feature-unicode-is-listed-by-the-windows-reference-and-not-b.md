---
id: GF-0122
title: Feature Unicode is listed by the Windows reference and not by Curl's Windows Features line
area: features
platform: windows
key: features:unicode-missing
severity: High
status: closed
scope: target
introduced-in:
opened: 2026-12-03_1440
closed: 2026-12-11_1627
regression: true
items: [features:Unicode]
touches: [Curl.Authentication.UnitLibrary, Curl.Authentication.UnitTests, Curl.Cli.UnitLibrary, Curl.Cli.UnitTests]
task: BL-6339
tasks: [BL-6339]
---
# GF-0122 - Feature Unicode is listed by the Windows reference and not by Curl's Windows Features line

## Summary

Curl differs from upstream curl in features: Feature Unicode is listed by the Windows reference and not by Curl's Windows Features line.

## Evidence

features:Unicode: expected listed (docs fallback, reference null), actual not listed, from the curl -V Features: line. Reproduce: powershell -NoProfile -File Gap/Tools/Measure-VersionGap.ps1 -OutDirectory $env:TEMP/gap-features

## Suggestion

Explained by ADR-0737: Unicode stays off until Curl's --aws-sigv4 signs a non-ASCII query the way the Windows build does, and until the harness's %if Unicode expansion is settled. Fix the signing in Curl.Authentication.UnitLibrary (AwsSigV4Headers.cs), then add Unicode to CurlVersionText.WindowsFeaturesLine in Curl.Cli.UnitLibrary (ADR-0018 says the Git reference lists it).

## Measurements

- 2026-12-03_1440: 1 of 1 items are gaps.
- 2026-12-03_1618: 0 of 1 items are gaps.
- 2026-12-03_1909: 0 of 1 items are gaps.
- 2026-12-03_2150: 0 of 1 items are gaps.
- 2026-12-06_1618: 0 of 1 items are gaps.
- 2026-12-06_1744: 1 of 1 items are gaps.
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
- 2026-12-03_1554: Filed BL-6339.
- 2026-12-03_1618: Closed: run 2026-12-03_1618 measured every item as match or excluded on windows.
- 2026-12-06_1744: Reopened as a regression: run 2026-12-06_1744 measured features:Unicode as gap again on windows.
- 2026-12-11_1627: Closed: run 2026-12-11_1627 measured every item as match or excluded on windows.
