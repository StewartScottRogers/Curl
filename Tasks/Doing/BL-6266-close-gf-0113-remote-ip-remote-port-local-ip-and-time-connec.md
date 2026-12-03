---
id: BL-6266
title: Close GF-0113: %{remote_ip}, %{remote_port}, %{local_ip} and %{time_connect} are empty or zero when the TLS handshake fails or times out after the TCP connect
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Networking.UnitLibrary, Curl.Networking.UnitTests, Curl.Console, Curl.Console.UnitTests]
requirement: none
created: 2026-12-02
completed:
---
# BL-6266 — Close GF-0113: %{remote_ip}, %{remote_port}, %{local_ip} and %{time_connect} are empty or zero when the TLS handshake fails or times out after the TCP connect

## Goal

Curl behaves as curl 8.23.0 does for every item of gap finding GF-0113 (%{remote_ip}, %{remote_port}, %{local_ip} and %{time_connect} are empty or zero when the TLS handshake fails or times out after the TCP connect), so a later gap analysis measures each of `behaviour:test5029`, `behaviour:test5030` as `match`.

## Context

- Finding: GF-0113, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: High. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `behaviour:test5029`, `behaviour:test5030`.
- Targeted curl version: 8.23.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.23.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

test5029 (-k https:// to a plain HTTP port, --connect-timeout 2, exit 28): <verify><stdout> differs at byte 13 (line 1): expected "remote_ip == 127.0.0.1", "remote_port == 8990", "local ip == 127.0.0.1", "time_connect == [non-zero]"; got "remote_ip == ", "remote_port == -1", "local ip == ", "time_connect == 0.000000". test5030 (-k https:// to the FTP port, exit 35) is the same, except that time_connect is right. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- <release>/tests/data $env:TEMP/raw.json 5029

Suggestion, copied from the finding:

In Curl.Networking.UnitLibrary (TcpConnector and its TLS step), record the peer and local endpoints and the connect timing as soon as the TCP connect completes, through ReportConnectionOpened or the ConnectResult's timings. Carry them on a failed ConnectResult so that exit 28 and exit 35 transfers still give remote_ip, remote_port, local_ip and time_connect to the write-out in Curl.Console, as curl 8.23.0 does.

## Acceptance criteria

- [ ] `behaviour:test5029`: Curl answers what curl 8.23.0 answers, `upstream test5029 passes`, so the item measures `match`.
- [ ] `behaviour:test5030`: Curl answers what curl 8.23.0 answers, `upstream test5030 passes`, so the item measures `match`.
- [ ] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [ ] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

## Log

- 2026-12-02: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: deb7ee6a fec37b0e 1fd5de8c 28346828.
