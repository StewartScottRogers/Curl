---
id: GF-0140
title: A Location header in a 103 response is kept, so a following redirect fails with exit 8 Multiple Location headers
area: behaviour
platform: windows
key: behaviour:location-header-of-informational-response-kept
severity: Critical
status: closed
scope: target
introduced-in:
opened: 2026-12-16_1923
closed: 2026-12-17_1320
regression: false
items: [behaviour:test1816]
touches: [Curl.Original.Protocol.Http.UnitLibrary, Curl.Original.Protocol.Http.UnitTests]
task: BL-6839
tasks: [BL-6839]
---
# GF-0140 - A Location header in a 103 response is kept, so a following redirect fails with exit 8 Multiple Location headers

## Summary

Curl differs from upstream curl in behaviour: A Location header in a 103 response is kept, so a following redirect fails with exit 8 Multiple Location headers.

## Evidence

test1816, a plain GET answered 103 with 'Location: tricky-thing' and then 301 with 'Location: over-there': expected 'reference curl exits 0; stdout 0 bytes: ', actual '<verify><stderr> differs at byte 0 (line 1): expected "http://127.0.0.1:8990/over-there", got the end'. Out of process the reference exits 0 and prints the redirect URL; Curl exits 8, and without --silent prints 'curl: (8) Multiple Location headers'. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- "$env:LOCALAPPDATA/Curl/gap/upstream/8.24.0/tests/data" "$env:TEMP/raw.json" 1816

## Suggestion

In Curl.Original.Protocol.Http.UnitLibrary, make HttpResponseHeadBuilder.KeepLocation ignore Location while the current head's status is 1xx, as curl 8.24.0's lib/http.c does ('Location:' is read only when k->httpcode/100 >= 2). The builder keeps the first value across all heads and compares later ones with it; StartHead has the status line, so it can record the status. Keep the refusal for two different values from 2xx up. Check the same rule in WsHeaderLines (Curl.Original.Protocol.Ws.UnitLibrary), which says it checks every head, and file it separately if it differs.

## Measurements

- 2026-12-16_1923: 1 of 1 items are gaps.
- 2026-12-17_1320: 0 of 1 items are gaps.
- 2026-12-18_1134: 0 of 1 items are gaps.
- 2026-12-18_2049: 0 of 1 items are gaps.
- 2026-12-28_2044: 0 of 1 items are gaps.
- 2026-12-31_0906: 0 of 1 items are gaps.

## Log

- 2026-12-16_1923: Opened by gap-behaviour.
- 2026-12-16_2109: Filed BL-6839.
- 2026-12-17_1320: Closed: run 2026-12-17_1320 measured every item as match or excluded on windows.
