---
id: GF-0033
title: Curl lists TLS-SRP in Features; the Windows reference build does not
area: features
platform: windows
key: features:tls-srp-not-in-reference
severity: Medium
status: closed
scope: target
introduced-in:
opened: 2026-10-08_1640
closed: 2026-10-10_0657
regression: false
items: [features:TLS-SRP]
touches: [Curl.Cli.UnitLibrary, Curl.Cli.UnitTests]
task: BL-1826
tasks: [BL-1826]
---
# GF-0033 - Curl lists TLS-SRP in Features; the Windows reference build does not

## Summary

Curl differs from upstream curl in features: Curl lists TLS-SRP in Features; the Windows reference build does not.

## Evidence

features:TLS-SRP expected not listed, actual listed (curl -V Features: line). The reference Features: line lacks TLS-SRP; Curl's CurlVersionText.FeaturesLine lists it. Reproduce: powershell -NoProfile -File Gap\Tools\Measure-VersionGap.ps1 -OutDirectory $env:TEMP\gap

## Suggestion

In Curl.Cli.UnitLibrary/CurlVersionText.cs, make FeaturesLine platform-specific and drop TLS-SRP from the Windows line, keeping it where the matched reference lists it. Update CurlVersionTextTests in Curl.Cli.UnitTests. Explained by ADR-0328 and ADR-0229: Curl runs TLS-SRP through its hand-built TLS 1.2 client as the OpenSSL build does; the Schannel reference does not offer it.

## Measurements

- 2026-10-08_1640: 1 of 1 items are gaps.
- 2026-10-08_2029: 1 of 1 items are gaps.
- 2026-10-10_0657: 0 of 1 items are gaps.
- 2026-10-11_0936: 0 of 1 items are gaps.
- 2026-10-11_1950: 0 of 1 items are gaps.
- 2026-10-12_0951: 0 of 1 items are gaps.
- 2026-10-12_2042: 0 of 1 items are gaps.
- 2026-10-13_1406: 0 of 1 items are gaps. 1 not in this run's measurement.
- 2026-10-14_0904: 0 of 1 items are gaps. 1 not in this run's measurement.
- 2026-10-15_0304: 0 of 1 items are gaps. 1 not in this run's measurement.
- 2026-10-15_0543: 0 of 1 items are gaps. 1 not in this run's measurement.
- 2026-10-15_0751: 0 of 1 items are gaps. 1 not in this run's measurement.
- 2026-10-15_1657: 0 of 1 items are gaps. 1 not in this run's measurement.
- 2026-10-17_2225: 0 of 1 items are gaps. 1 not in this run's measurement.
- 2026-10-19_0804: 0 of 1 items are gaps. 1 not in this run's measurement.
- 2026-10-19_1329: 0 of 1 items are gaps. 1 not in this run's measurement.
- 2026-10-22_0148: 0 of 1 items are gaps. 1 not in this run's measurement.
- 2026-10-23_1637: 0 of 1 items are gaps. 1 not in this run's measurement.
- 2026-10-25_1542: 0 of 1 items are gaps. 1 not in this run's measurement.
- 2026-10-30_2103: 0 of 1 items are gaps. 1 not in this run's measurement.
- 2026-10-31_1828: 0 of 1 items are gaps. 1 not in this run's measurement.
- 2026-11-02_0859: 0 of 1 items are gaps. 1 not in this run's measurement.
- 2026-11-03_1616: 0 of 1 items are gaps. 1 not in this run's measurement.
- 2026-11-14_0201: 0 of 1 items are gaps. 1 not in this run's measurement.
- 2026-11-15_1929: 0 of 1 items are gaps. 1 not in this run's measurement.
- 2026-12-02_1655: 0 of 1 items are gaps. 1 not in this run's measurement.
- 2026-12-03_1440: 0 of 1 items are gaps. 1 not in this run's measurement.
- 2026-12-03_1618: 0 of 1 items are gaps. 1 not in this run's measurement.
- 2026-12-03_1909: 0 of 1 items are gaps. 1 not in this run's measurement.
- 2026-12-03_2150: 0 of 1 items are gaps. 1 not in this run's measurement.
- 2026-12-06_1618: 0 of 1 items are gaps. 1 not in this run's measurement.
- 2026-12-06_1744: 0 of 1 items are gaps. 1 not in this run's measurement.
- 2026-12-11_1627: 0 of 1 items are gaps. 1 not in this run's measurement.
- 2026-12-11_1826: 0 of 1 items are gaps. 1 not in this run's measurement.
- 2026-12-16_1923: 0 of 1 items are gaps. 1 not in this run's measurement.
- 2026-12-17_1320: 0 of 1 items are gaps. 1 not in this run's measurement.
- 2026-12-18_1134: 0 of 1 items are gaps. 1 not in this run's measurement.
- 2026-12-18_2049: 0 of 1 items are gaps. 1 not in this run's measurement.
- 2026-12-28_2044: 0 of 1 items are gaps. 1 not in this run's measurement.
- 2026-12-31_0906: 0 of 1 items are gaps. 1 not in this run's measurement.

## Log

- 2026-10-08_1640: Opened by gap-features.
- 2026-10-08_1731: Filed BL-1826.
- 2026-10-10_0657: Closed: run 2026-10-10_0657 measured every item as match or excluded.
