---
id: GF-0109
title: A Set-Cookie attribute with an empty name (=path=/x) loses the HttpOnly and Secure attributes after it
area: behaviour
platform: windows
key: behaviour:set-cookie-nameless-attribute-stops-parsing
severity: High
status: closed
scope: target
introduced-in:
opened: 2026-12-02_1655
closed: 2026-12-03_1440
regression: false
items: [behaviour:test3611]
touches: [Curl.Cookies.UnitLibrary, Curl.Cookies.UnitTests]
task: BL-6262
tasks: [BL-6262]
---
# GF-0109 - A Set-Cookie attribute with an empty name (=path=/x) loses the HttpOnly and Secure attributes after it

## Summary

Curl differs from upstream curl in behaviour: A Set-Cookie attribute with an empty name (=path=/x) loses the HttpOnly and Secure attributes after it.

## Evidence

test3611 (Set-Cookie: session=content;=path=/insane; HttpOnly; Secure; path=/moo, -c jar): <verify><file> dump3611 differs at byte 135 (line 5): expected "#HttpOnly_my-machine\tFALSE\t/moo\tTRUE\t0\tsession\tcontent", got "my-machine\tFALSE\t/moo\tFALSE\t0\tsession\tcontent". Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- <release>/tests/data $env:TEMP/raw.json 3611

## Suggestion

In Curl.Cookies.UnitLibrary/SetCookieParser.cs, make TryApplyAttribute ignore an attribute part with an empty name (part.Name.Length == 0) and go on to the next part, as curl 8.23.0 does. Today the parts after it are lost. Add a unit test that HttpOnly, Secure and path after '=path=/insane' all apply.

## Measurements

- 2026-12-02_1655: 1 of 1 items are gaps.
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

- 2026-12-02_1655: Opened by gap-behaviour.
- 2026-12-02_1821: Filed BL-6262.
- 2026-12-03_1440: Closed: run 2026-12-03_1440 measured every item as match or excluded on windows.
