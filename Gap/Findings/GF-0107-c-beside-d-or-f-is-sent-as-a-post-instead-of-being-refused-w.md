---
id: GF-0107
title: -C - beside -d or -F is sent as a POST instead of being refused with exit 43 'HTTP upload cannot be resumed'
area: behaviour
platform: windows
key: behaviour:continue-at-dash-beside-post-body-not-refused
severity: Critical
status: closed
scope: target
introduced-in:
opened: 2026-12-02_1655
closed: 2026-12-03_1440
regression: false
items: [behaviour:test2271, behaviour:test2272]
touches: [Curl.Cli.UnitLibrary, Curl.Cli.UnitTests]
task: BL-6260
tasks: [BL-6260]
---
# GF-0107 - -C - beside -d or -F is sent as a POST instead of being refused with exit 43 'HTTP upload cannot be resumed'

## Summary

Curl differs from upstream curl in behaviour: -C - beside -d or -F is sent as a POST instead of being refused with exit 43 'HTTP upload cannot be resumed'.

## Evidence

test2271 (-d foobar -C -): <verify><stderr> differs at byte 0 (line 1): expected "curl: (43) HTTP upload cannot be resumed", got the progress meter, then "curl: (52) Empty reply from server". test2272 (-F name=value -C -) is the same. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- <release>/tests/data $env:TEMP/raw.json 2271

## Suggestion

In Curl.Cli.UnitLibrary/CommandLineParser.cs, make BodyRefusal call ContinueAtWithBodyRefusal when group.ResumeFromOutputSize (-C -) is set as well as when ResumeFrom > 0. A -F form or a -d body sent as a POST then gets CommandLineRefusal.ContinueAtWithBody (exit 43, refused at transfer setup with no progress meter); -G still passes. Explained by ADR-1531: it pinned -C N beside -d/-F but listed -C - as accepted, which upstream 8.23.0's cases 2271 and 2272 contradict.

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
- 2026-12-02_1821: Filed BL-6260.
- 2026-12-03_1440: Closed: run 2026-12-03_1440 measured every item as match or excluded on windows.
