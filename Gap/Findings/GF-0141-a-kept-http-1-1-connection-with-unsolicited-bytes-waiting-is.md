---
id: GF-0141
title: A kept HTTP/1.1 connection with unsolicited bytes waiting is reused, so the stray response is taken as the next one
area: behaviour
platform: windows
key: behaviour:idle-connection-with-unsolicited-data-reused
severity: Critical
status: closed
scope: target
introduced-in:
opened: 2026-12-16_1923
closed: 2026-12-17_1320
regression: false
items: [behaviour:test1701]
touches: [Curl.Networking.UnitLibrary, Curl.Networking.UnitTests, Curl.Protocol.Abstractions.UnitLibrary, Curl.Protocol.Abstractions.UnitTests]
task: BL-6840
tasks: [BL-6840]
---
# GF-0141 - A kept HTTP/1.1 connection with unsolicited bytes waiting is reused, so the stray response is taken as the next one

## Summary

Curl differs from upstream curl in behaviour: A kept HTTP/1.1 connection with unsolicited bytes waiting is reused, so the stray response is taken as the next one.

## Evidence

test1701, two plain GETs under --rate 1/s where the server sends a second, unrequested response on the idle connection: expected 'upstream test1701 passes', actual '<verify><stdout> differs at byte 7 (line 2): expected "second\n", got "stray\n"'. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- "$env:LOCALAPPDATA/Curl/gap/upstream/8.24.0/tests/data" "$env:TEMP/raw.json" 1701

## Suggestion

In Curl.Networking.UnitLibrary, change PoolingConnector.IsFoundDead to follow curl 8.24.0's lib/conncache.c: check an idle, non-multiplexed connection on every reuse, however short its idle time, and refuse it when its peer closed it or when any input is waiting on it. Today it asks only after LivenessCheckIdleTime (one second), and HasPeerClosed answers true only for a close (StreamConnection: readable with Available == 0), never for waiting bytes. Add a non-blocking input-pending answer beside IConnection.HasPeerClosed in Curl.Protocol.Abstractions.UnitLibrary, and implement it in the wrapping connections that forward HasPeerClosed. Curl 8.24.0 keeps the one-second skip only for a connection still in use, so leave multiplexed HTTP/2 and HTTP/3 connections as they are. The current behaviour is explained by ADR-0467, whose BL-2203 amendment measured curl 8.22.0 skipping the check under one second; amend it. The same change should also bring test675 (GF-0078) back to match, so do this first.

## Measurements

- 2026-12-16_1923: 1 of 1 items are gaps.
- 2026-12-17_1320: 0 of 1 items are gaps.
- 2026-12-18_1134: 0 of 1 items are gaps.
- 2026-12-18_2049: 0 of 1 items are gaps.
- 2026-12-28_2044: 0 of 1 items are gaps.
- 2026-12-31_0906: 0 of 1 items are gaps.

## Log

- 2026-12-16_1923: Opened by gap-behaviour.
- 2026-12-16_2109: Filed BL-6840.
- 2026-12-17_1320: Closed: run 2026-12-17_1320 measured every item as match or excluded on windows.
