---
id: GF-0063
title: --mail-from '<addr> RET=HDRS' gains a trailing '>' after the parameters; curl sends an address that starts with '<' as given
area: behaviour
platform: windows
key: behaviour:smtp-mail-from-with-parameters-rewrapped
severity: High
status: closed
scope: target
introduced-in:
opened: 2026-10-10_0657
closed: 2026-10-11_0936
regression: false
items: [behaviour:test3215]
touches: [Curl.Protocol.Smtp.UnitLibrary, Curl.Protocol.Smtp.UnitTests]
task: BL-1993
tasks: [BL-1993]
---
# GF-0063 - --mail-from '<addr> RET=HDRS' gains a trailing '>' after the parameters; curl sends an address that starts with '<' as given

## Summary

Curl differs from upstream curl in behaviour: --mail-from '<addr> RET=HDRS' gains a trailing '>' after the parameters; curl sends an address that starts with '<' as given.

## Evidence

behaviour:test3215 (--mail-from "<sender@example.com> RET=HDRS") expected 'upstream test3215 passes', actual '<verify><protocol> differs at byte 50 (line 2): expected "MAIL FROM:<sender@example.com> RET=HDRS\r\n", got "MAIL FROM:<sender@example.com> RET=HDRS>\r\n"'. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- "$env:LOCALAPPDATA/Curl/gap/upstream/8.21.0/tests/data" C:/Temp/gap/raw.json 3215

## Suggestion

In Curl.Protocol.Smtp.UnitLibrary's SmtpMailTransaction, send a --mail-from (and --mail-rcpt) value that already starts with '<' as given, adding no closing '>', as curl 8.21.0's smtp.c does, so DSN parameters (RET=, NOTIFY=) survive.

## Measurements

- 2026-10-10_0657: 1 of 1 items are gaps.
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
- 2026-10-10_0756: Filed BL-1993.
- 2026-10-11_0936: Closed: run 2026-10-11_0936 measured every item as match or excluded.
