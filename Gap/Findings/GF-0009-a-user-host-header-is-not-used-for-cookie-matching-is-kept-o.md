---
id: GF-0009
title: A user Host: header is not used for cookie matching, is kept on a redirect to another host, and a lower-case 'host:' does not remove it
area: behaviour
platform: windows
key: behaviour:custom-host-header-handling
severity: High
status: closed
scope: target
introduced-in:
opened: 2026-10-08_1640
closed: 2026-12-06_1744
regression: true
items: [behaviour:test62, behaviour:test1258, behaviour:test184, behaviour:test461]
touches: [Curl.Protocol.Http.UnitLibrary, Curl.Protocol.Http.UnitTests, Curl.Cookies.UnitLibrary, Curl.Cookies.UnitTests]
task: BL-6306
tasks: [BL-1802, BL-6306]
---
# GF-0009 - A user Host: header is not used for cookie matching, is kept on a redirect to another host, and a lower-case 'host:' does not remove it

## Summary

Curl differs from upstream curl in behaviour: A user Host: header is not used for cookie matching, is kept on a redirect to another host, and a lower-case 'host:' does not remove it.

## Evidence

Every item expects 'upstream test<N> passes'. test62 actual: <verify><protocol> differs at byte 88 (line 5): expected 'Cookie: test2=yes; test=yes', got an empty line. test1258 (-H 'Host: localhost'): expected 'Cookie: I-am=here', got an empty line. test184 (-L -H 'Host: another.visitor...' through a proxy, Location to yet.another.host): expected 'Host: yet.another.host', got 'Host: another.visitor.stay.a.while.stay.foreeeeeever'. test461 (-H host:): expected 'User-Agent: curl/8.21.0', got 'Host:'. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- "$env:LOCALAPPDATA/Curl/gap/upstream/8.21.0/tests/data" C:/Temp/gap/raw.json 62,1258,184,461

## Suggestion

In Curl.Protocol.Http.UnitLibrary (HttpCustomHeader, HttpRequestHeadFormatter) and the cookie lookup in Curl.Cookies.UnitLibrary: match header names case-insensitively, so '-H host:' removes Host. On the first request, use a custom Host header's name as the cookie host, as curl does. Drop the custom Host when -L follows to a different host (curl's 'this_is_a_follow' with a host change).

## Measurements

- 2026-10-08_1640: 4 of 4 items are gaps.
- 2026-10-08_2029: 0 of 4 items are gaps.
- 2026-10-10_0657: 0 of 4 items are gaps.
- 2026-10-11_0936: 0 of 4 items are gaps.
- 2026-10-11_1950: 0 of 4 items are gaps.
- 2026-10-12_0951: 0 of 4 items are gaps.
- 2026-10-12_2042: 0 of 4 items are gaps.
- 2026-10-13_1406: 0 of 4 items are gaps.
- 2026-10-14_0904: 0 of 4 items are gaps.
- 2026-10-15_0304: 0 of 4 items are gaps.
- 2026-10-15_0543: 0 of 4 items are gaps.
- 2026-10-15_0751: 0 of 4 items are gaps.
- 2026-10-15_1657: 0 of 4 items are gaps.
- 2026-10-17_2225: 0 of 4 items are gaps.
- 2026-10-19_0804: 0 of 4 items are gaps.
- 2026-10-19_1329: 0 of 4 items are gaps.
- 2026-10-22_0148: 0 of 4 items are gaps.
- 2026-10-23_1637: 0 of 4 items are gaps.
- 2026-10-25_1542: 0 of 4 items are gaps.
- 2026-10-30_2103: 0 of 4 items are gaps.
- 2026-10-31_1828: 0 of 4 items are gaps.
- 2026-11-02_0859: 0 of 4 items are gaps.
- 2026-11-03_1616: 0 of 4 items are gaps.
- 2026-11-14_0201: 0 of 4 items are gaps.
- 2026-11-15_1929: 0 of 4 items are gaps.
- 2026-12-02_1655: 0 of 4 items are gaps.
- 2026-12-03_1440: 3 of 4 items are gaps.
- 2026-12-03_1618: 0 of 4 items are gaps.
- 2026-12-03_1909: 0 of 4 items are gaps.
- 2026-12-03_2150: 0 of 4 items are gaps.
- 2026-12-06_1618: 3 of 4 items are gaps.
- 2026-12-06_1744: 0 of 4 items are gaps.
- 2026-12-11_1627: 0 of 4 items are gaps.
- 2026-12-11_1826: 0 of 4 items are gaps.
- 2026-12-16_1923: 0 of 4 items are gaps.
- 2026-12-17_1320: 0 of 4 items are gaps.
- 2026-12-18_1134: 0 of 4 items are gaps.
- 2026-12-18_2049: 0 of 4 items are gaps.
- 2026-12-28_2044: 0 of 4 items are gaps.
- 2026-12-31_0906: 0 of 4 items are gaps.

## Log

- 2026-10-08_1640: Opened by gap-behaviour.
- 2026-10-08_1731: Filed BL-1802.
- 2026-10-08_2029: Closed: run 2026-10-08_2029 measured every item as match or excluded.
- 2026-12-03_1440: Reopened as a regression: run 2026-12-03_1440 measured behaviour:test62, behaviour:test1258, behaviour:test461 as gap again on windows.
- 2026-12-03_1554: Filed BL-6306.
- 2026-12-03_1618: Closed: run 2026-12-03_1618 measured every item as match or excluded on windows.
- 2026-12-06_1618: Reopened as a regression: run 2026-12-06_1618 measured behaviour:test62, behaviour:test1258, behaviour:test461 as gap again on windows.
- 2026-12-06_1744: Closed: run 2026-12-06_1744 measured every item as match or excluded on windows.
