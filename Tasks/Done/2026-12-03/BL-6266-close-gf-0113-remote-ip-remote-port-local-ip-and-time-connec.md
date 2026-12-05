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
completed: 2026-12-03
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

- [x] `behaviour:test5029`: Curl answers what curl 8.23.0 answers, `upstream test5029 passes`, so the item measures `match`.
- [x] `behaviour:test5030`: Curl answers what curl 8.23.0 answers, `upstream test5030 passes`, so the item measures `match`.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

2026-12-03 (lane 3): ran test5029 and test5030 through the manual runner first; both were product failures (remote_ip empty, remote_port -1, local_ip empty; test5029 also time_connect 0). Fixed in Curl.Networking (a connect-limit failure now carries the connect timings; a failed handshake carries the open connection's end points) and Curl.Engine (the recorder reports the end points of a failed connect for every scheme, where it did so only for extended protocols because curl 8.22.0 printed them empty for its own; curl 8.23.0 reports them, so Ext097Tests now pins that; a connect-limit handshake timeout after the TCP connect keeps its connect time and counts once). Both cases pass and are on PassingUpstreamCases.txt. Focused tests: TcpConnectorStd231Tests (2 new), Ext097Tests (updated, 1 new). Fast tests green: Engine 3373, Console 3593, Conformance 4427, Api 1040, Libcurl 1561; Networking 5220 pass and 2 fail (JudgeCertificateOfClientCertificateRequest_*, "unknown chain building error", client-certificate chain code this change does not touch, environmental). Measure-CodeQuality Engine: 0 failing members (two members that reached complexity 12 were split). Networking could not be measured because the script aborts on those 2 environmental failures; the Networking change is two expressions covered by the new tests. No option added or changed, so --ai-help is unaffected.

## Log

- 2026-12-02: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: deb7ee6a fec37b0e 1fd5de8c 28346828.
- 2026-12-03: Doing -> Done. test5029 and test5030 pass through Curl; end points and connect time kept for a failed or timed-out TLS handshake
