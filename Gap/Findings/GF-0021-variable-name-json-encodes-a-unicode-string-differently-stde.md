---
id: GF-0021
title: --variable ... {{name:json}} encodes a Unicode string differently (stderr)
area: behaviour
platform: windows
key: behaviour:variable-json-function-unicode
severity: Medium
status: closed
scope: target
introduced-in:
opened: 2026-10-08_1640
closed: 2026-12-06_1744
regression: true
items: [behaviour:test268]
touches: [Curl.Cli.UnitLibrary, Curl.Cli.UnitTests]
task: BL-6315
tasks: [BL-1814, BL-6315]
---
# GF-0021 - --variable ... {{name:json}} encodes a Unicode string differently (stderr)

## Summary

Curl differs from upstream curl in behaviour: --variable ... {{name:json}} encodes a Unicode string differently (stderr).

## Evidence

behaviour:test268 expected 'upstream test268 passes' (the reference curl exits 0), actual 'stderr differs' from the reference curl. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- "$env:LOCALAPPDATA/Curl/gap/upstream/8.21.0/tests/data" C:/Temp/gap/raw.json 268

## Suggestion

In Curl.Cli.UnitLibrary's --variable / --expand-* expansion, make the ':json' function escape a Unicode string byte for byte as curl 8.21.0 does: control characters as \uXXXX, and bytes >= 0x80 passed through. Make the stderr match the reference for upstream tests/data/test268.

## Measurements

- 2026-10-08_1640: 1 of 1 items are gaps.
- 2026-10-08_2029: 1 of 1 items are gaps.
- 2026-10-10_0657: 0 of 1 items are gaps.
- 2026-10-11_0936: 0 of 1 items are gaps.
- 2026-10-11_1950: 0 of 1 items are gaps.
- 2026-10-12_0951: 0 of 1 items are gaps.
- 2026-10-12_2042: 0 of 1 items are gaps.
- 2026-10-13_1406: 0 of 1 items are gaps.
- 2026-10-14_0904: 0 of 1 items are gaps.
- 2026-10-15_0304: 0 of 1 items are gaps.
- 2026-10-15_0543: 0 of 1 items are gaps.
- 2026-10-15_0751: 0 of 1 items are gaps.
- 2026-10-15_1657: 0 of 1 items are gaps.
- 2026-10-17_2225: 0 of 1 items are gaps.
- 2026-10-19_0804: 0 of 1 items are gaps.
- 2026-10-19_1329: 0 of 1 items are gaps.
- 2026-10-22_0148: 0 of 1 items are gaps.
- 2026-10-23_1637: 0 of 1 items are gaps.
- 2026-10-25_1542: 0 of 1 items are gaps.
- 2026-10-30_2103: 0 of 1 items are gaps.
- 2026-10-31_1828: 0 of 1 items are gaps.
- 2026-11-02_0859: 0 of 1 items are gaps.
- 2026-11-03_1616: 0 of 1 items are gaps.
- 2026-11-14_0201: 0 of 1 items are gaps.
- 2026-11-15_1929: 0 of 1 items are gaps.
- 2026-12-02_1655: 0 of 1 items are gaps.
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

- 2026-10-08_1640: Opened by gap-behaviour.
- 2026-10-08_1731: Filed BL-1814.
- 2026-10-10_0657: Closed: run 2026-10-10_0657 measured every item as match or excluded.
- 2026-12-03_1440: Reopened as a regression: run 2026-12-03_1440 measured behaviour:test268 as gap again on windows.
- 2026-12-03_1554: Filed BL-6315.
- 2026-12-03_1618: Closed: run 2026-12-03_1618 measured every item as match or excluded on windows.
- 2026-12-06_1618: Reopened as a regression: run 2026-12-06_1618 measured behaviour:test268 as gap again on windows.
- 2026-12-06_1744: Closed: run 2026-12-06_1744 measured every item as match or excluded on windows.
