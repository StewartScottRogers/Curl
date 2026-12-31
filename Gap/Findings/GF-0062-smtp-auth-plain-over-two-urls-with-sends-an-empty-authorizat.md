---
id: GF-0062
title: SMTP AUTH PLAIN over two URLs with -: sends an empty authorization identity; upstream expects user, user, password
area: behaviour
platform: windows
key: behaviour:smtp-plain-message-on-connection-reuse
severity: High
status: closed
scope: target
introduced-in:
opened: 2026-10-10_0657
closed: 2026-10-10_2142
regression: false
items: [behaviour:test938]
touches: [Curl.Authentication.UnitLibrary, Curl.Authentication.UnitTests, Curl.Protocol.Smtp.UnitLibrary, Curl.Protocol.Smtp.UnitTests]
task: BL-1992
tasks: [BL-1992, BL-2027]
---
# GF-0062 - SMTP AUTH PLAIN over two URLs with -: sends an empty authorization identity; upstream expects user, user, password

## Summary

Curl differs from upstream curl in behaviour: SMTP AUTH PLAIN over two URLs with -: sends an empty authorization identity; upstream expects user, user, password.

## Evidence

behaviour:test938 (two smtp URLs joined by -:, -u user.one:secret then user.two:secret) expected 'upstream test938 passes', actual '<verify><protocol> differs at byte 25 (line 3): expected "dXNlci5vbmUAdXNlci5vbmUAc2VjcmV0\r\n", got "AHVzZXIub25lAHNlY3JldA==\r\n"': curl sends 'user.one NUL user.one NUL secret' and Curl sends 'NUL user.one NUL secret'. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- "$env:LOCALAPPDATA/Curl/gap/upstream/8.21.0/tests/data" C:/Temp/gap/raw.json 938

## Suggestion

Measure test938's command line against the reference with Record-CurlExchange.ps1 -Smtp to confirm when curl 8.21.0 fills PLAIN's authorization identity with the user name. Then make Curl.Authentication.UnitLibrary's PLAIN message (and Curl.Protocol.Smtp.UnitLibrary's SmtpSaslAuthentication) build it the same way, keeping the empty identity where test833-style cases expect it.

## Measurements

- 2026-10-10_0657: 1 of 1 items are gaps.
- 2026-10-10_2142: 0 of 1 items are gaps (behaviour:test938 excluded, disabled-upstream).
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
- 2026-10-10_0756: Filed BL-1992.
- 2026-10-10_2142: Closed: BL-2027's re-measurement (Measure-UpstreamCases.cs, case 938, then ConvertTo-BehaviourMeasurement.ps1) measured every item as excluded, reason disabled-upstream: curl 8.21.0 lists 938 in tests/data/DISABLED, and BL-1992 measured real curl 8.21.0 sending the same PLAIN message as Curl (ADR-0470).
