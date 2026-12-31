---
id: GF-0111
title: -O -J -i writes a 103 Early Hints response into the URL-named file, overwriting an existing file, instead of exiting 23
area: behaviour
platform: windows
key: behaviour:remote-header-name-opens-output-on-informational-response
severity: High
status: closed
scope: target
introduced-in:
opened: 2026-12-02_1655
closed: 2026-12-06_1744
regression: true
items: [behaviour:test3037]
touches: [Curl.Console, Curl.Console.UnitTests]
task: BL-6331
tasks: [BL-6264, BL-6331]
---
# GF-0111 - -O -J -i writes a 103 Early Hints response into the URL-named file, overwriting an existing file, instead of exiting 23

## Summary

Curl differs from upstream curl in behaviour: -O -J -i writes a 103 Early Hints response into the URL-named file, overwriting an existing file, instead of exiting 23.

## Evidence

test3037 (-O -J -i --output-dir, reply '103 Early Hints' then a 200 with Content-Disposition filename=victim3037, and victim3037 already exists holding 'original'): <verify><file> victim3037 differs at byte 0 (line 1): expected "original", got "HTTP/1.1 103 Early Hints". Upstream expects exit 23. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- <release>/tests/data $env:TEMP/raw.json 3037

## Suggestion

In Curl.Console/RemoteHeaderNameStream.cs, do not open the output file for a 1xx informational response's header lines. Hold them, or open nothing, until the final response's headers decide the name. A name already taken then fails as it does for a 2xx ('File exists', exit 23) and the existing file is kept, as curl 8.23.0 does.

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
- 2026-12-02_1821: Filed BL-6264.
- 2026-12-03_1554: Filed BL-6331.
- 2026-12-03_1618: Closed: run 2026-12-03_1618 measured every item as match or excluded on windows.
- 2026-12-06_1618: Reopened as a regression: run 2026-12-06_1618 measured behaviour:test3037 as gap again on windows.
- 2026-12-06_1744: Closed: run 2026-12-06_1744 measured every item as match or excluded on windows.
