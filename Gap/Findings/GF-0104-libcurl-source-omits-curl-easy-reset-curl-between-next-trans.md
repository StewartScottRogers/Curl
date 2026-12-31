---
id: GF-0104
title: --libcurl source omits curl_easy_reset(curl) between --next transfers
area: behaviour
platform: windows
key: behaviour:libcurl-source-missing-easy-reset-between-next
severity: High
status: closed
scope: target
introduced-in:
opened: 2026-12-02_1655
closed: 2026-12-03_1440
regression: false
items: [behaviour:test1679, behaviour:test1687]
touches: [Curl.Cli.UnitLibrary, Curl.Cli.UnitTests]
task: BL-6257
tasks: [BL-6257]
---
# GF-0104 - --libcurl source omits curl_easy_reset(curl) between --next transfers

## Summary

Curl differs from upstream curl in behaviour: --libcurl source omits curl_easy_reset(curl) between --next transfers.

## Evidence

test1687: <verify><file> (test1687.c) differs at byte 1753 (line 46): expected "  curl_easy_reset(curl);\r\n", got "  curl_easy_setopt(curl, CURLOPT_VERBOSE, 1L);\r\n". test1679 differs at byte 1781 (line 44) in the same way. Upstream test1687 is named '--libcurl resets the handle between --next operations'. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- <release>/tests/data $env:TEMP/raw.json 1687

## Suggestion

In Curl.Cli.UnitLibrary/LibcurlSourceCode.cs, make BodyLines write '  curl_easy_reset(curl);' before each transfer's option lines, from the second transfer on (after the previous transfer's 'result = curl_easy_perform(curl);' and its blank line), as curl 8.23.0 does.

## Measurements

- 2026-12-02_1655: 2 of 2 items are gaps.
- 2026-12-03_1440: 0 of 2 items are gaps.
- 2026-12-03_1618: 0 of 2 items are gaps.
- 2026-12-03_1909: 0 of 2 items are gaps.
- 2026-12-03_2150: 0 of 2 items are gaps.
- 2026-12-06_1618: 0 of 2 items are gaps.
- 2026-12-06_1744: 0 of 2 items are gaps.
- 2026-12-11_1627: 0 of 2 items are gaps.
- 2026-12-11_1826: 0 of 2 items are gaps.
- 2026-12-16_1923: 0 of 2 items are gaps.
- 2026-12-17_1320: 0 of 2 items are gaps.
- 2026-12-18_1134: 0 of 2 items are gaps.
- 2026-12-18_2049: 0 of 2 items are gaps.
- 2026-12-28_2044: 0 of 2 items are gaps.
- 2026-12-31_0906: 0 of 2 items are gaps.

## Log

- 2026-12-02_1655: Opened by gap-behaviour.
- 2026-12-02_1821: Filed BL-6257.
- 2026-12-03_1440: Closed: run 2026-12-03_1440 measured every item as match or excluded on windows.
