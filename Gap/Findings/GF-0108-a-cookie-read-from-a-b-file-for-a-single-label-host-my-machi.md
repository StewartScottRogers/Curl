---
id: GF-0108
title: A cookie read from a -b file for a single-label host (my-machine) is dropped as a public suffix and never sent
area: behaviour
platform: windows
key: behaviour:cookie-file-single-label-domain-dropped
severity: High
status: closed
scope: target
introduced-in:
opened: 2026-12-02_1655
closed: 2026-12-06_1744
regression: true
items: [behaviour:test2582]
touches: [Curl.Cookies.UnitLibrary, Curl.Cookies.UnitTests]
task: BL-6330
tasks: [BL-6261, BL-6330]
---
# GF-0108 - A cookie read from a -b file for a single-label host (my-machine) is dropped as a public suffix and never sent

## Summary

Curl differs from upstream curl in behaviour: A cookie read from a -b file for a single-label host (my-machine) is dropped as a public suffix and never sent.

## Evidence

test2582 (-b file holding 'my-machine FALSE / FALSE 0 world crazy', GET http://my-machine/): <verify><protocol> differs at byte 81 (line 5): expected "Cookie: world=crazy", got the end of the request head. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- <release>/tests/data $env:TEMP/raw.json 2582

## Suggestion

In Curl.Cookies.UnitLibrary, change CookieStore.IsSetOnPublicSuffix and PublicSuffixList.IsCookieFileDomainAcceptable so that a cookie-file domain of a single label, read without tailmatch (a host-only cookie), is kept. libpsl's implicit '*' rule must not drop it. curl 8.23.0 sends it to the host of that exact name. Keep test409's drop of a real listed public suffix.

## Measurements

- 2026-12-02_1655: 1 of 1 items are gaps.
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

- 2026-12-02_1655: Opened by gap-behaviour.
- 2026-12-02_1821: Filed BL-6261.
- 2026-12-03_1554: Filed BL-6330.
- 2026-12-03_1618: Closed: run 2026-12-03_1618 measured every item as match or excluded on windows.
- 2026-12-06_1618: Reopened as a regression: run 2026-12-06_1618 measured behaviour:test2582 as gap again on windows.
- 2026-12-06_1744: Closed: run 2026-12-06_1744 measured every item as match or excluded on windows.
