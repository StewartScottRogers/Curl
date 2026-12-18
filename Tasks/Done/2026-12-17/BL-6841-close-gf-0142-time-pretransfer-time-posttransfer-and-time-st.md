---
id: BL-6841
title: Close GF-0142: time_pretransfer, time_posttransfer and time_starttransfer are non-zero after a failed connect or TLS handshake timeout
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Original.Protocol.Http.UnitLibrary, Curl.Original.Protocol.Http.UnitTests, Curl.Engine.UnitLibrary, Curl.Engine.UnitTests]
requirement: none
created: 2026-12-16
completed: 2026-12-17
---
# BL-6841 — Close GF-0142: time_pretransfer, time_posttransfer and time_starttransfer are non-zero after a failed connect or TLS handshake timeout

## Goal

Curl behaves as curl 8.24.0 does for every item of gap finding GF-0142 (time_pretransfer, time_posttransfer and time_starttransfer are non-zero after a failed connect or TLS handshake timeout), so a later gap analysis measures each of `behaviour:test1696`, `behaviour:test1698` as `match`.

## Context

- Finding: GF-0142, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: High. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `behaviour:test1696`, `behaviour:test1698`.
- Targeted curl version: 8.24.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.24.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

test1698 (connect refused, exit 7): expected 'upstream test1698 passes', actual '<verify><stdout> differs at byte 8 (line 1): expected "pre=0.000000 post=0.000000 start=0.000000\r\n", got "pre=0.001019 post=0.001019 start=0.001019\r\n"'. test1696 (TLS handshake timeout, exit 28): the same, got "pre=2.010936 post=2.010936 start=2.010936\r\n". Both binaries were probed by hand and the reference printed zeros in both situations. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- "$env:LOCALAPPDATA/Curl/gap/upstream/8.24.0/tests/data" "$env:TEMP/raw.json" 1698

Suggestion, copied from the finding:

Leave the three stamps null when the transfer failed before its request phase. In Curl.Original.Protocol.Http.UnitLibrary, HttpProtocolHandler.Connecting.cs's FailedConnectReport builds TransferTimings with 'failed' as RequestReady, RequestSent and FirstByteReceived; pass null for those and keep it for Completed. In Curl.Engine.UnitLibrary, EndPointReportingProtocolHandler.UnphasedTimingsOf stamps them at the end for curl's other schemes on a failed connect; pass null there too. curl 8.24.0's lib/multi.c (mstate_enter_completed) now stamps them only when the transfer had reached MSTATE_DO ('multi: do not set transfer timers when failing before DO'). Update the unit tests that pin the old values. The current behaviour is explained by ADR-0075, which measured curl 8.21.0 setting all three after a failed connect; supersede that decision.

## Acceptance criteria

- [x] `behaviour:test1696`: Curl answers what curl 8.24.0 answers, `upstream test1696 passes`, so the item measures `match`.
- [x] `behaviour:test1698`: Curl answers what curl 8.24.0 answers, `upstream test1698 passes`, so the item measures `match`.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

Failed connect and TLS handshake leave pretransfer, posttransfer and starttransfer null (0.000000), as curl 8.24.0 (ADR-1651, supersedes ADR-0075 on this). Changed HttpProtocolHandler.FailedConnectReport and EndPointReportingProtocolHandler.UnphasedTimingsOf; updated the pinning tests; test1696 and test1698 added to PassingUpstreamCases.txt (ratchet green). No option changed, so --ai-help is unaffected.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 2101210c 9c2570a1 1fd5de8c 28346828.
- 2026-12-17: Doing -> Done. GF-0142 closed: failed connect and TLS handshake leave pretransfer, posttransfer and starttransfer zero as curl 8.24.0 (ADR-1651); test1696 and test1698 in the ratchet
