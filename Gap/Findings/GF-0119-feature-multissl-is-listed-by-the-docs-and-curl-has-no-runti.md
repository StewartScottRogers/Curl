---
id: GF-0119
title: Feature MultiSSL is listed by the docs and Curl has no runtime choice between TLS backends
area: features
platform: windows
key: features:multissl-missing
severity: High
status: closed
scope: target
introduced-in:
opened: 2026-12-03_1440
closed: 2026-12-06_1744
regression: true
items: [features:MultiSSL]
touches: [Curl.Tls.UnitLibrary, Curl.Tls.UnitTests, Curl.Cli.UnitLibrary, Curl.Cli.UnitTests]
task: BL-6336
tasks: [BL-6336]
---
# GF-0119 - Feature MultiSSL is listed by the docs and Curl has no runtime choice between TLS backends

## Summary

Curl differs from upstream curl in features: Feature MultiSSL is listed by the docs and Curl has no runtime choice between TLS backends.

## Evidence

features:MultiSSL: expected listed (docs fallback, reference null), actual not listed, from the curl -V Features: line. Reproduce: powershell -NoProfile -File Gap/Tools/Measure-VersionGap.ps1 -OutDirectory $env:TEMP/gap-features

## Suggestion

Explained by ADR-0021 (MultiSSL names several TLS backends to choose from; Curl has one) and ADR-0162 (the hand-built TLS client and the SslStream provider sit behind ITlsProvider). To list it, add a runtime backend selector in Curl.Tls.UnitLibrary that picks between those providers, then add MultiSSL to CurlVersionText.FeaturesLine and WindowsFeaturesLine in Curl.Cli.UnitLibrary.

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
- 2026-12-03_1554: Filed BL-6336.
- 2026-12-03_1618: Closed: run 2026-12-03_1618 measured every item as match or excluded on windows.
- 2026-12-06_1618: Reopened as a regression: run 2026-12-06_1618 measured features:MultiSSL as gap again on windows.
- 2026-12-06_1744: Closed: run 2026-12-06_1744 measured every item as match or excluded on windows.
