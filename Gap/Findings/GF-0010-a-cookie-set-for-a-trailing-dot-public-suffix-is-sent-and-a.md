---
id: GF-0010
title: A cookie set for a trailing-dot public suffix is sent, and a -b name=value cookie follows a redirect to another host
area: behaviour
platform: windows
key: behaviour:cookie-domain-matching
severity: High
status: closed
scope: target
introduced-in:
opened: 2026-10-08_1640
closed: 2026-12-11_1826
regression: true
items: [behaviour:test1629, behaviour:test2015]
touches: [Curl.Cookies.UnitLibrary, Curl.Cookies.UnitTests]
task: BL-6307
tasks: [BL-1803, BL-6307]
---
# GF-0010 - A cookie set for a trailing-dot public suffix is sent, and a -b name=value cookie follows a redirect to another host

## Summary

Curl differs from upstream curl in behaviour: A cookie set for a trailing-dot public suffix is sent, and a -b name=value cookie follows a redirect to another host.

## Evidence

Both items expect 'upstream test<N> passes'. test1629 actual: <verify><protocol> differs at byte 156 (line 10): expected an empty line, got 'Cookie: something=1'. The reply set 'Domain=co.uk.', which the PSL must refuse, and the reference curl exits 0 and sends no cookie. test2015 (-b 'test=yes' -x ... --location to a new host): expected an empty line, got 'Cookie: test=yes'. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- "$env:LOCALAPPDATA/Curl/gap/upstream/8.21.0/tests/data" C:/Temp/gap/raw.json 1629,2015

## Suggestion

In Curl.Cookies.UnitLibrary: strip a trailing dot from both the Domain attribute and the request host before the PublicSuffixList check, so 'co.uk.' is refused as a public suffix. Bind a -b name=value cookie to the first URL's host, so it is not sent after a redirect to another host, as upstream test2015 expects.

## Measurements

- 2026-10-08_1640: 2 of 2 items are gaps.
- 2026-10-08_2029: 1 of 2 items are gaps.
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
- 2026-12-03_1440: 1 of 2 items are gaps.
- 2026-12-03_1618: 0 of 2 items are gaps.
- 2026-12-03_1909: 0 of 2 items are gaps.
- 2026-12-03_2150: 0 of 2 items are gaps.
- 2026-12-06_1618: 1 of 2 items are gaps.
- 2026-12-06_1744: 0 of 2 items are gaps.
- 2026-12-11_1627: 1 of 2 items are gaps.
- 2026-12-11_1826: 0 of 2 items are gaps.
- 2026-12-16_1923: 0 of 2 items are gaps.
- 2026-12-17_1320: 0 of 2 items are gaps.
- 2026-12-18_1134: 0 of 2 items are gaps.
- 2026-12-18_2049: 0 of 2 items are gaps.
- 2026-12-28_2044: 0 of 2 items are gaps.
- 2026-12-31_0906: 0 of 2 items are gaps.

## Log

- 2026-10-08_1640: Opened by gap-behaviour.
- 2026-10-08_1731: Filed BL-1803.
- 2026-10-10_0657: Closed: run 2026-10-10_0657 measured every item as match or excluded.
- 2026-12-03_1440: Reopened as a regression: run 2026-12-03_1440 measured behaviour:test1629 as gap again on windows.
- 2026-12-03_1554: Filed BL-6307.
- 2026-12-03_1618: Closed: run 2026-12-03_1618 measured every item as match or excluded on windows.
- 2026-12-06_1618: Reopened as a regression: run 2026-12-06_1618 measured behaviour:test1629 as gap again on windows.
- 2026-12-06_1744: Closed: run 2026-12-06_1744 measured every item as match or excluded on windows.
- 2026-12-11_1627: Reopened as a regression: run 2026-12-11_1627 measured behaviour:test1629 as gap again on windows.
- 2026-12-11_1826: Closed: run 2026-12-11_1826 measured every item as match or excluded on windows.
