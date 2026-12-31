---
id: GF-0113
title: %{remote_ip}, %{remote_port}, %{local_ip} and %{time_connect} are empty or zero when the TLS handshake fails or times out after the TCP connect
area: behaviour
platform: windows
key: behaviour:writeout-connect-info-lost-on-tls-handshake-failure
severity: High
status: closed
scope: target
introduced-in:
opened: 2026-12-02_1655
closed: 2026-12-03_1440
regression: false
items: [behaviour:test5029, behaviour:test5030]
touches: [Curl.Networking.UnitLibrary, Curl.Networking.UnitTests, Curl.Console, Curl.Console.UnitTests]
task: BL-6266
tasks: [BL-6266]
---
# GF-0113 - %{remote_ip}, %{remote_port}, %{local_ip} and %{time_connect} are empty or zero when the TLS handshake fails or times out after the TCP connect

## Summary

Curl differs from upstream curl in behaviour: %{remote_ip}, %{remote_port}, %{local_ip} and %{time_connect} are empty or zero when the TLS handshake fails or times out after the TCP connect.

## Evidence

test5029 (-k https:// to a plain HTTP port, --connect-timeout 2, exit 28): <verify><stdout> differs at byte 13 (line 1): expected "remote_ip == 127.0.0.1", "remote_port == 8990", "local ip == 127.0.0.1", "time_connect == [non-zero]"; got "remote_ip == ", "remote_port == -1", "local ip == ", "time_connect == 0.000000". test5030 (-k https:// to the FTP port, exit 35) is the same, except that time_connect is right. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- <release>/tests/data $env:TEMP/raw.json 5029

## Suggestion

In Curl.Networking.UnitLibrary (TcpConnector and its TLS step), record the peer and local endpoints and the connect timing as soon as the TCP connect completes, through ReportConnectionOpened or the ConnectResult's timings. Carry them on a failed ConnectResult so that exit 28 and exit 35 transfers still give remote_ip, remote_port, local_ip and time_connect to the write-out in Curl.Console, as curl 8.23.0 does.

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
- 2026-12-02_1821: Filed BL-6266.
- 2026-12-03_1440: Closed: run 2026-12-03_1440 measured every item as match or excluded on windows.
