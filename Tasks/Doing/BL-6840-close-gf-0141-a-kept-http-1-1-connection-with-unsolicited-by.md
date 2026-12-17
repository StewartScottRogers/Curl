---
id: BL-6840
title: Close GF-0141: A kept HTTP/1.1 connection with unsolicited bytes waiting is reused, so the stray response is taken as the next one
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Networking.UnitLibrary, Curl.Networking.UnitTests, Curl.Protocol.Abstractions.UnitLibrary, Curl.Protocol.Abstractions.UnitTests]
requirement: none
created: 2026-12-16
completed:
---
# BL-6840 — Close GF-0141: A kept HTTP/1.1 connection with unsolicited bytes waiting is reused, so the stray response is taken as the next one

## Goal

Curl behaves as curl 8.24.0 does for every item of gap finding GF-0141 (A kept HTTP/1.1 connection with unsolicited bytes waiting is reused, so the stray response is taken as the next one), so a later gap analysis measures each of `behaviour:test1701` as `match`.

## Context

- Finding: GF-0141, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: Critical. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `behaviour:test1701`.
- Targeted curl version: 8.24.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.24.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

test1701, two plain GETs under --rate 1/s where the server sends a second, unrequested response on the idle connection: expected 'upstream test1701 passes', actual '<verify><stdout> differs at byte 7 (line 2): expected "second\n", got "stray\n"'. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- "$env:LOCALAPPDATA/Curl/gap/upstream/8.24.0/tests/data" "$env:TEMP/raw.json" 1701

Suggestion, copied from the finding:

In Curl.Networking.UnitLibrary, change PoolingConnector.IsFoundDead to follow curl 8.24.0's lib/conncache.c: check an idle, non-multiplexed connection on every reuse, however short its idle time, and refuse it when its peer closed it or when any input is waiting on it. Today it asks only after LivenessCheckIdleTime (one second), and HasPeerClosed answers true only for a close (StreamConnection: readable with Available == 0), never for waiting bytes. Add a non-blocking input-pending answer beside IConnection.HasPeerClosed in Curl.Protocol.Abstractions.UnitLibrary, and implement it in the wrapping connections that forward HasPeerClosed. Curl 8.24.0 keeps the one-second skip only for a connection still in use, so leave multiplexed HTTP/2 and HTTP/3 connections as they are. The current behaviour is explained by ADR-0467, whose BL-2203 amendment measured curl 8.22.0 skipping the check under one second; amend it. The same change should also bring test675 (GF-0078) back to match, so do this first.

## Acceptance criteria

- [ ] `behaviour:test1701`: Curl answers what curl 8.24.0 answers, `upstream test1701 passes`, so the item measures `match`.
- [ ] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [ ] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 7797f3fa 1fd5de8c 28346828.
