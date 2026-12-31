---
id: GF-0061
title: POP3 with CRAM-MD5 as the only offered mechanism sends no AUTH at all
area: behaviour
platform: windows
key: behaviour:pop3-cram-md5-not-attempted
severity: High
status: closed
scope: target
introduced-in:
opened: 2026-10-10_0657
closed: 2026-10-11_1950
regression: false
items: [behaviour:test891]
touches: [Curl.Protocol.Pop3.UnitLibrary, Curl.Protocol.Pop3.UnitTests]
task: BL-2082
tasks: [BL-1991, BL-2082]
---
# GF-0061 - POP3 with CRAM-MD5 as the only offered mechanism sends no AUTH at all

## Summary

Curl differs from upstream curl in behaviour: POP3 with CRAM-MD5 as the only offered mechanism sends no AUTH at all.

## Evidence

behaviour:test891 (pop3 -u user:secret, CAPA offering only CRAM-MD5, its challenge answered with a bare LF) expected 'upstream test891 passes', actual '<verify><protocol> differs at byte 6 (line 2): expected "AUTH CRAM-MD5\r\n", got the end'. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- "$env:LOCALAPPDATA/Curl/gap/upstream/8.21.0/tests/data" C:/Temp/gap/raw.json 891

## Suggestion

In Curl.Protocol.Pop3.UnitLibrary's Pop3Login, send AUTH CRAM-MD5 when CAPA offers it and credentials are given, as curl 8.21.0 does. Read a continuation that ends in a bare LF as a reply line, then fail as curl does.

## Measurements

- 2026-10-10_0657: 1 of 1 items are gaps.
- 2026-10-11_0936: 1 of 1 items are gaps.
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
- 2026-12-03_1440: 0 of 1 items are gaps.
- 2026-12-03_1618: 0 of 1 items are gaps.
- 2026-12-03_1909: 0 of 1 items are gaps.
- 2026-12-03_2150: 0 of 1 items are gaps.
- 2026-12-06_1618: 0 of 1 items are gaps.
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

- 2026-10-10_0657: Opened by gap-behaviour.
- 2026-10-10_0756: Filed BL-1991.
- 2026-10-11_1029: Filed BL-2082.
- 2026-10-11_1950: Closed: run 2026-10-11_1950 measured every item as match or excluded.
