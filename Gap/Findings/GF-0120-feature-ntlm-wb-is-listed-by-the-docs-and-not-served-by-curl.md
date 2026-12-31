---
id: GF-0120
title: Feature NTLM_WB is listed by the docs and not served by Curl
area: features
platform: windows
key: features:ntlm-wb-missing
severity: High
status: closed
scope: target
introduced-in:
opened: 2026-12-03_1440
closed: 2026-12-06_1744
regression: true
items: [features:NTLM_WB]
touches: [Curl.Ntlm.UnitLibrary, Curl.Ntlm.UnitTests, Curl.Cli.UnitLibrary, Curl.Cli.UnitTests]
task: BL-6337
tasks: [BL-6337]
---
# GF-0120 - Feature NTLM_WB is listed by the docs and not served by Curl

## Summary

Curl differs from upstream curl in features: Feature NTLM_WB is listed by the docs and not served by Curl.

## Evidence

features:NTLM_WB: expected listed (docs fallback, reference null), actual not listed, from the curl -V Features: line. Reproduce: powershell -NoProfile -File Gap/Tools/Measure-VersionGap.ps1 -OutDirectory $env:TEMP/gap-features

## Suggestion

Hand-build the winbind NTLM helper protocol (the ntlm_auth helper that curl's ntlm_wb speaks over pipes) in Curl.Ntlm.UnitLibrary, with Curl.Ntlm.UnitTests, beside the hand-built NTLM (ADR-0156). Then add NTLM_WB to CurlVersionText.FeaturesLine only, since the Git reference's Windows build does not list it (ADR-0018) and Windows has no winbind helper. List it once the helper answers.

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
- 2026-12-03_1554: Filed BL-6337.
- 2026-12-03_1618: Closed: run 2026-12-03_1618 measured every item as match or excluded on windows.
- 2026-12-06_1618: Reopened as a regression: run 2026-12-06_1618 measured features:NTLM_WB as gap again on windows.
- 2026-12-06_1744: Closed: run 2026-12-06_1744 measured every item as match or excluded on windows.
