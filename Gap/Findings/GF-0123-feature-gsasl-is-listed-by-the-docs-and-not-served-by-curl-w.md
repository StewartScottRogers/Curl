---
id: GF-0123
title: Feature gsasl is listed by the docs and not served by Curl, which answers SCRAM with not builtin
area: features
platform: windows
key: features:gsasl-missing
severity: High
status: closed
scope: target
introduced-in:
opened: 2026-12-03_1440
closed: 2026-12-06_1744
regression: true
items: [features:gsasl]
touches: [Curl.Authentication.UnitLibrary, Curl.Authentication.UnitTests, Curl.Original.Protocol.Imap.UnitLibrary, Curl.Original.Protocol.Imap.UnitTests, Curl.Original.Protocol.Pop3.UnitLibrary, Curl.Original.Protocol.Pop3.UnitTests, Curl.Cli.UnitLibrary, Curl.Cli.UnitTests]
task: BL-6340
tasks: [BL-6340]
---
# GF-0123 - Feature gsasl is listed by the docs and not served by Curl, which answers SCRAM with not builtin

## Summary

Curl differs from upstream curl in features: Feature gsasl is listed by the docs and not served by Curl, which answers SCRAM with not builtin.

## Evidence

features:gsasl: expected listed (docs fallback, reference null), actual not listed, from the curl -V Features: line. Reproduce: powershell -NoProfile -File Gap/Tools/Measure-VersionGap.ps1 -OutDirectory $env:TEMP/gap-features

## Suggestion

Explained by ADR-0021 (SCRAM through libgsasl; Curl answers SCRAM with not builtin in ImapAuthentication and Pop3Login). To close it, hand-build SCRAM-SHA-1 (RFC 5802) as a mechanism in Curl.Authentication.UnitLibrary beside SaslAuthenticator, with its tests, let ImapAuthentication and Pop3Login use it, then add gsasl to CurlVersionText.FeaturesLine in Curl.Cli.UnitLibrary.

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
- 2026-12-03_1554: Filed BL-6340.
- 2026-12-03_1618: Closed: run 2026-12-03_1618 measured every item as match or excluded on windows.
- 2026-12-06_1618: Reopened as a regression: run 2026-12-06_1618 measured features:gsasl as gap again on windows.
- 2026-12-06_1744: Closed: run 2026-12-06_1744 measured every item as match or excluded on windows.
