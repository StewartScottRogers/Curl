---
id: GF-0142
title: time_pretransfer, time_posttransfer and time_starttransfer are non-zero after a failed connect or TLS handshake timeout
area: behaviour
platform: windows
key: behaviour:writeout-transfer-timers-set-after-failed-connect
severity: High
status: closed
scope: target
introduced-in:
opened: 2026-12-16_1923
closed: 2026-12-17_1320
regression: false
items: [behaviour:test1696, behaviour:test1698]
touches: [Curl.Original.Protocol.Http.UnitLibrary, Curl.Original.Protocol.Http.UnitTests, Curl.Engine.UnitLibrary, Curl.Engine.UnitTests]
task: BL-6841
tasks: [BL-6841]
---
# GF-0142 - time_pretransfer, time_posttransfer and time_starttransfer are non-zero after a failed connect or TLS handshake timeout

## Summary

Curl differs from upstream curl in behaviour: time_pretransfer, time_posttransfer and time_starttransfer are non-zero after a failed connect or TLS handshake timeout.

## Evidence

test1698 (connect refused, exit 7): expected 'upstream test1698 passes', actual '<verify><stdout> differs at byte 8 (line 1): expected "pre=0.000000 post=0.000000 start=0.000000\r\n", got "pre=0.001019 post=0.001019 start=0.001019\r\n"'. test1696 (TLS handshake timeout, exit 28): the same, got "pre=2.010936 post=2.010936 start=2.010936\r\n". Both binaries were probed by hand and the reference printed zeros in both situations. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- "$env:LOCALAPPDATA/Curl/gap/upstream/8.24.0/tests/data" "$env:TEMP/raw.json" 1698

## Suggestion

Leave the three stamps null when the transfer failed before its request phase. In Curl.Original.Protocol.Http.UnitLibrary, HttpProtocolHandler.Connecting.cs's FailedConnectReport builds TransferTimings with 'failed' as RequestReady, RequestSent and FirstByteReceived; pass null for those and keep it for Completed. In Curl.Engine.UnitLibrary, EndPointReportingProtocolHandler.UnphasedTimingsOf stamps them at the end for curl's other schemes on a failed connect; pass null there too. curl 8.24.0's lib/multi.c (mstate_enter_completed) now stamps them only when the transfer had reached MSTATE_DO ('multi: do not set transfer timers when failing before DO'). Update the unit tests that pin the old values. The current behaviour is explained by ADR-0075, which measured curl 8.21.0 setting all three after a failed connect; supersede that decision.

## Measurements

- 2026-12-16_1923: 2 of 2 items are gaps.
- 2026-12-17_1320: 0 of 2 items are gaps.
- 2026-12-18_1134: 0 of 2 items are gaps.
- 2026-12-18_2049: 0 of 2 items are gaps.
- 2026-12-28_2044: 0 of 2 items are gaps.
- 2026-12-31_0906: 0 of 2 items are gaps.

## Log

- 2026-12-16_1923: Opened by gap-behaviour.
- 2026-12-16_2109: Filed BL-6841.
- 2026-12-17_1320: Closed: run 2026-12-17_1320 measured every item as match or excluded on windows.
