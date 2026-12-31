---
id: GF-0023
title: -w '\n' written to stdout on Windows ends in CR LF where upstream expects LF
area: behaviour
platform: windows
key: behaviour:writeout-stdout-line-feed
severity: High
status: closed
scope: target
introduced-in:
opened: 2026-10-08_1640
closed: 2026-12-06_1744
regression: true
items: [behaviour:test1341]
touches: [Curl.Output.UnitLibrary, Curl.Output.UnitTests, Curl.Console, Curl.Console.UnitTests]
task: BL-6317
tasks: [BL-1816, BL-6317]
---
# GF-0023 - -w '\n' written to stdout on Windows ends in CR LF where upstream expects LF

## Summary

Curl differs from upstream curl in behaviour: -w '\n' written to stdout on Windows ends in CR LF where upstream expects LF.

## Evidence

behaviour:test1341 (-J -O -D - -w 'curl saved to filename %{filename_effective}\n') expected 'upstream test1341 passes', actual: <verify><file2> stdout1341 differs at byte 342 (line 9): expected '... name1341\n', got '... name1341\r\n'. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- "$env:LOCALAPPDATA/Curl/gap/upstream/8.21.0/tests/data" C:/Temp/gap/raw.json 1341

## Suggestion

In Curl.Output.UnitLibrary / Curl.Console's -w writer, write a -w line feed to stdout as LF, as upstream's <file2> expects. Keep CR LF only for the %output{} file targets ADR-0081 covers, unless a fresh measurement of the Windows reference curl shows CR LF on stdout too. In that case record it in the item's notes for a 'reference-diverges' cross-check.

## Measurements

- 2026-10-08_1640: 1 of 1 items are gaps.
- 2026-10-08_2029: 0 of 1 items are gaps.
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
- 2026-10-08_1731: Filed BL-1816.
- 2026-10-08_2029: Closed: run 2026-10-08_2029 measured every item as match or excluded.
- 2026-12-03_1440: Reopened as a regression: run 2026-12-03_1440 measured behaviour:test1341 as gap again on windows.
- 2026-12-03_1554: Filed BL-6317.
- 2026-12-03_1618: Closed: run 2026-12-03_1618 measured every item as match or excluded on windows.
- 2026-12-06_1618: Reopened as a regression: run 2026-12-06_1618 measured behaviour:test1341 as gap again on windows.
- 2026-12-06_1744: Closed: run 2026-12-06_1744 measured every item as match or excluded on windows.
