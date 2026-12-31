---
id: GF-0105
title: An ipfs:// or ipns:// path's %2F is decoded, so '..' segments climb out of the gateway path
area: behaviour
platform: windows
key: behaviour:ipfs-encoded-slash-decoded-into-path-traversal
severity: High
status: closed
scope: target
introduced-in:
opened: 2026-12-02_1655
closed: 2026-12-06_1744
regression: true
items: [behaviour:test1691, behaviour:test1692]
touches: [Curl.Core.UnitLibrary, Curl.Core.UnitTests]
task: BL-6329
tasks: [BL-6258, BL-6329]
---
# GF-0105 - An ipfs:// or ipns:// path's %2F is decoded, so '..' segments climb out of the gateway path

## Summary

Curl differs from upstream curl in behaviour: An ipfs:// or ipns:// path's %2F is decoded, so '..' segments climb out of the gateway path.

## Evidence

test1691: <verify><protocol> differs at byte 5 (line 1): expected "GET /private/gateway/ipfs/bafybeidecnvkrygux6uoukouzps5ofkeevoqland7kopseiod6pzqvjg7u/%2F..%2F..%2F..%2F..%2F..%2Fadmin/config HTTP/1.1", got "GET /admin/config HTTP/1.1". test1692 (ipns) is the same. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- <release>/tests/data $env:TEMP/raw.json 1691

## Suggestion

In Curl.Core.UnitLibrary/IpfsGatewayRewriter.cs (TryBuildPath, PercentDecode, TryPercentEncodePath), keep an encoded slash in the input path encoded: re-encode a decoded '/' from the ipfs/ipns path as uppercase %2F, as curl 8.23.0 does. The dot segments then stay literal and the request stays under the gateway's /ipfs/<cid>/ prefix. Add unit tests for both schemes.

## Measurements

- 2026-12-02_1655: 2 of 2 items are gaps.
- 2026-12-03_1440: 2 of 2 items are gaps.
- 2026-12-03_1618: 0 of 2 items are gaps.
- 2026-12-03_1909: 0 of 2 items are gaps.
- 2026-12-03_2150: 0 of 2 items are gaps.
- 2026-12-06_1618: 2 of 2 items are gaps.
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
- 2026-12-02_1821: Filed BL-6258.
- 2026-12-03_1554: Filed BL-6329.
- 2026-12-03_1618: Closed: run 2026-12-03_1618 measured every item as match or excluded on windows.
- 2026-12-06_1618: Reopened as a regression: run 2026-12-06_1618 measured behaviour:test1691, behaviour:test1692 as gap again on windows.
- 2026-12-06_1744: Closed: run 2026-12-06_1744 measured every item as match or excluded on windows.
