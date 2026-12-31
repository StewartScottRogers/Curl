---
id: GF-0017
title: --compressed mishandles 'Content-Encoding: none' and a broken deflate header
area: behaviour
platform: windows
key: behaviour:content-encoding-edge-cases
severity: High
status: closed
scope: target
introduced-in:
opened: 2026-10-08_1640
closed: 2026-12-06_1744
regression: true
items: [behaviour:test223, behaviour:test328]
touches: [Curl.Protocol.Http.UnitLibrary, Curl.Protocol.Http.UnitTests]
task: BL-6312
tasks: [BL-1810, BL-6312]
---
# GF-0017 - --compressed mishandles 'Content-Encoding: none' and a broken deflate header

## Summary

Curl differs from upstream curl in behaviour: --compressed mishandles 'Content-Encoding: none' and a broken deflate header.

## Evidence

Both items expect 'upstream test<N> passes'. test328 (Content-Encoding: none): the --output file against <reply><data> differs at byte 119 (line 7): expected 'Q- What did 0 say to 8? A- Nice Belt!', got the end. test223 (broken deflate header): stderr differs from the reference curl, which exits 61. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- "$env:LOCALAPPDATA/Curl/gap/upstream/8.21.0/tests/data" C:/Temp/gap/raw.json 223,328

## Suggestion

In Curl.Protocol.Http.UnitLibrary's HttpContentCoding / HttpContentDecoder: treat 'none' (like 'identity') as no coding and pass the body through. For a deflate stream with a bad header, fail with exit 61 and curl 8.21.0's exact message ('Error while processing content unencoding: ...').

## Measurements

- 2026-10-08_1640: 2 of 2 items are gaps.
- 2026-10-08_2029: 0 of 2 items are gaps.
- 2026-10-10_0657: 0 of 2 items are gaps.
- 2026-10-11_0936: 0 of 2 items are gaps.
- 2026-10-11_1950: 0 of 2 items are gaps.
- 2026-10-12_0951: 0 of 2 items are gaps.
- 2026-10-12_2042: 0 of 2 items are gaps.
- 2026-10-13_1406: 0 of 2 items are gaps.
- 2026-10-14_0904: 0 of 2 items are gaps.
- 2026-10-15_0304: 0 of 2 items are gaps.
- 2026-10-15_0543: 0 of 2 items are gaps.
- 2026-10-15_0751: 0 of 2 items are gaps.
- 2026-10-15_1657: 0 of 2 items are gaps.
- 2026-10-17_2225: 0 of 2 items are gaps.
- 2026-10-19_0804: 0 of 2 items are gaps.
- 2026-10-19_1329: 0 of 2 items are gaps.
- 2026-10-22_0148: 0 of 2 items are gaps.
- 2026-10-23_1637: 0 of 2 items are gaps.
- 2026-10-25_1542: 0 of 2 items are gaps.
- 2026-10-30_2103: 0 of 2 items are gaps.
- 2026-10-31_1828: 0 of 2 items are gaps.
- 2026-11-02_0859: 0 of 2 items are gaps.
- 2026-11-03_1616: 0 of 2 items are gaps.
- 2026-11-14_0201: 0 of 2 items are gaps.
- 2026-11-15_1929: 0 of 2 items are gaps.
- 2026-12-02_1655: 0 of 2 items are gaps.
- 2026-12-03_1440: 2 of 2 items are gaps.
- 2026-12-03_1618: 0 of 2 items are gaps.
- 2026-12-03_1909: 0 of 2 items are gaps.
- 2026-12-03_2150: 0 of 2 items are gaps.
- 2026-12-06_1618: 2 of 2 items are gaps.
- 2026-12-06_1744: 0 of 2 items are gaps.
- 2026-12-11_1627: 0 of 2 items are gaps.
- 2026-12-11_1826: 0 of 2 items are gaps.
- 2026-12-16_1923: 0 of 2 items are gaps.
- 2026-12-17_1320: 0 of 2 items are gaps.
- 2026-12-18_1134: 0 of 2 items are gaps.
- 2026-12-18_2049: 0 of 2 items are gaps.
- 2026-12-28_2044: 0 of 2 items are gaps.
- 2026-12-31_0906: 0 of 2 items are gaps.

## Log

- 2026-10-08_1640: Opened by gap-behaviour.
- 2026-10-08_1731: Filed BL-1810.
- 2026-10-08_2029: Closed: run 2026-10-08_2029 measured every item as match or excluded.
- 2026-12-03_1440: Reopened as a regression: run 2026-12-03_1440 measured behaviour:test223, behaviour:test328 as gap again on windows.
- 2026-12-03_1554: Filed BL-6312.
- 2026-12-03_1618: Closed: run 2026-12-03_1618 measured every item as match or excluded on windows.
- 2026-12-06_1618: Reopened as a regression: run 2026-12-06_1618 measured behaviour:test223, behaviour:test328 as gap again on windows.
- 2026-12-06_1744: Closed: run 2026-12-06_1744 measured every item as match or excluded on windows.
