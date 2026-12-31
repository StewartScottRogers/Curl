---
id: GF-0011
title: --url @file and --url @- are taken as a literal URL instead of a list of URLs to read
area: behaviour
platform: windows
key: behaviour:url-option-reads-at-file
severity: High
status: closed
scope: target
introduced-in:
opened: 2026-10-08_1640
closed: 2026-12-18_2049
regression: true
items: [behaviour:test488, behaviour:test489, behaviour:test2012]
touches: [Curl.Cli.UnitLibrary, Curl.Cli.UnitTests]
task: BL-6876
tasks: [BL-1804, BL-2004, BL-2076, BL-6308, BL-6876]
---
# GF-0011 - --url @file and --url @- are taken as a literal URL instead of a list of URLs to read

## Summary

Curl differs from upstream curl in behaviour: --url @file and --url @- are taken as a literal URL instead of a list of URLs to read.

## Evidence

Every item expects 'upstream test<N> passes'. test488 (--url @-) actual: <verify><protocol> differs at byte 5 (line 1): expected 'GET /a HTTP/1.1', got 'GET / HTTP/1.1'. test489 (--url @%LOGDIR/urls): expected 'GET /a HTTP/1.1', got 'GET /repos/Curl.gap/.../urls HTTP/1.1'. test2012: expected 'PUT /2012 HTTP/1.1', got 'PUT /repos/Curl.gap/.../urls HTTP/1.1'. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- "$env:LOCALAPPDATA/Curl/gap/upstream/8.21.0/tests/data" C:/Temp/gap/raw.json 488,489,2012

## Suggestion

In Curl.Cli.UnitLibrary's --url option (CommandLineOptionTable / its applier), support curl 8.21.0's '@file' and '@-' forms: read the file or stdin, add one URL per non-blank line, and pair them with -o/--output and -T in order. Keep --ai-help's url entry right.

## Measurements

- 2026-10-08_1640: 3 of 3 items are gaps.
- 2026-10-08_2029: 3 of 3 items are gaps.
- 2026-10-10_0657: 2 of 3 items are gaps.
- 2026-10-11_0936: 2 of 3 items are gaps.
- 2026-10-11_1950: 0 of 3 items are gaps.
- 2026-10-12_0951: 0 of 3 items are gaps.
- 2026-10-12_2042: 0 of 3 items are gaps.
- 2026-10-13_1406: 0 of 3 items are gaps.
- 2026-10-14_0904: 0 of 3 items are gaps.
- 2026-10-15_0304: 0 of 3 items are gaps.
- 2026-10-15_0543: 0 of 3 items are gaps.
- 2026-10-15_0751: 0 of 3 items are gaps.
- 2026-10-15_1657: 0 of 3 items are gaps.
- 2026-10-17_2225: 0 of 3 items are gaps.
- 2026-10-19_0804: 0 of 3 items are gaps.
- 2026-10-19_1329: 0 of 3 items are gaps.
- 2026-10-22_0148: 0 of 3 items are gaps.
- 2026-10-23_1637: 0 of 3 items are gaps.
- 2026-10-25_1542: 0 of 3 items are gaps.
- 2026-10-30_2103: 0 of 3 items are gaps.
- 2026-10-31_1828: 0 of 3 items are gaps.
- 2026-11-02_0859: 0 of 3 items are gaps.
- 2026-11-03_1616: 0 of 3 items are gaps.
- 2026-11-14_0201: 0 of 3 items are gaps.
- 2026-11-15_1929: 0 of 3 items are gaps.
- 2026-12-02_1655: 0 of 3 items are gaps.
- 2026-12-03_1440: 2 of 3 items are gaps.
- 2026-12-03_1618: 0 of 3 items are gaps.
- 2026-12-03_1909: 0 of 3 items are gaps.
- 2026-12-03_2150: 0 of 3 items are gaps.
- 2026-12-06_1618: 2 of 3 items are gaps.
- 2026-12-06_1744: 0 of 3 items are gaps.
- 2026-12-11_1627: 0 of 3 items are gaps.
- 2026-12-11_1826: 0 of 3 items are gaps.
- 2026-12-16_1923: 0 of 3 items are gaps.
- 2026-12-17_1320: 0 of 3 items are gaps.
- 2026-12-18_1134: 1 of 3 items are gaps.
- 2026-12-18_2049: 0 of 3 items are gaps.
- 2026-12-28_2044: 0 of 3 items are gaps.
- 2026-12-31_0906: 0 of 3 items are gaps.

## Log

- 2026-10-08_1640: Opened by gap-behaviour.
- 2026-10-08_1731: Filed BL-1804.
- 2026-10-10_0756: Filed BL-2004.
- 2026-10-11_1029: Filed BL-2076.
- 2026-10-11_1950: Closed: run 2026-10-11_1950 measured every item as match or excluded.
- 2026-12-03_1440: Reopened as a regression: run 2026-12-03_1440 measured behaviour:test488, behaviour:test489 as gap again on windows.
- 2026-12-03_1554: Filed BL-6308.
- 2026-12-03_1618: Closed: run 2026-12-03_1618 measured every item as match or excluded on windows.
- 2026-12-06_1618: Reopened as a regression: run 2026-12-06_1618 measured behaviour:test488, behaviour:test489 as gap again on windows.
- 2026-12-06_1744: Closed: run 2026-12-06_1744 measured every item as match or excluded on windows.
- 2026-12-18_1134: Reopened as a regression: run 2026-12-18_1134 measured behaviour:test489 as gap again on windows.
- 2026-12-18_1441: Filed BL-6876.
- 2026-12-18_2049: Closed: run 2026-12-18_2049 measured every item as match or excluded on windows.
