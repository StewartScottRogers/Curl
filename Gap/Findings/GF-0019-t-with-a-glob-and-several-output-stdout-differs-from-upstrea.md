---
id: GF-0019
title: -T with a glob and several --output: stdout differs from upstream's %EMPTY expectation
area: behaviour
platform: windows
key: behaviour:upload-glob-stdout
severity: High
status: closed
scope: target
introduced-in:
opened: 2026-10-08_1640
closed: 2026-10-10_0657
regression: false
items: [behaviour:test2013, behaviour:test2014]
touches: [Curl.Console, Curl.Console.UnitTests]
task: BL-1812
tasks: [BL-1812]
---
# GF-0019 - -T with a glob and several --output: stdout differs from upstream's %EMPTY expectation

## Summary

Curl differs from upstream curl in behaviour: -T with a glob and several --output: stdout differs from upstream's %EMPTY expectation.

## Evidence

Both items expect 'upstream test<N> passes'. test2013 actual: <verify><stdout> differs at byte 0 (line 1): expected '%EMPTY', got the end. test2014 has the same shape. Curl wrote nothing to stdout. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- "$env:LOCALAPPDATA/Curl/gap/upstream/8.21.0/tests/data" C:/Temp/gap/raw.json 2013,2014

## Suggestion

First confirm against the reference curl what test2013/2014 write to stdout with -T '{1,2}' and --output per transfer (Curl.Console's output routing). If the reference also writes nothing, the difference is the harness not reading upstream's %EMPTY. If the reference writes something, route the upload responses that have no --output left to stdout as curl does.

## Measurements

- 2026-10-08_1640: 2 of 2 items are gaps.
- 2026-10-08_2029: 2 of 2 items are gaps.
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
- 2026-12-03_1440: 0 of 2 items are gaps.
- 2026-12-03_1618: 0 of 2 items are gaps.
- 2026-12-03_1909: 0 of 2 items are gaps.
- 2026-12-03_2150: 0 of 2 items are gaps.
- 2026-12-06_1618: 0 of 2 items are gaps.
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
- 2026-10-08_1731: Filed BL-1812.
- 2026-10-10_0657: Closed: run 2026-10-10_0657 measured every item as match or excluded.
