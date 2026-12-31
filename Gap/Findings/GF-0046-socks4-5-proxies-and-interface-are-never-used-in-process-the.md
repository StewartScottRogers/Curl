---
id: GF-0046
title: SOCKS4/5 proxies and --interface are never used in process: the request goes straight to the server and their exit codes (97, 7, 45) never arise
area: behaviour
platform: windows
key: behaviour:in-process-runner-bypasses-socks-and-interface-binding
severity: High
status: closed
scope: target
introduced-in:
opened: 2026-10-10_0657
closed: 2026-10-11_0936
regression: false
items: [behaviour:test702, behaviour:test703, behaviour:test704, behaviour:test705, behaviour:test716, behaviour:test728, behaviour:test729, behaviour:test713, behaviour:test714, behaviour:test715, behaviour:test1084, behaviour:test1085]
touches: [Curl.Networking.UnitLibrary, Curl.Networking.UnitTests, Curl.Protocol.Ftp.UnitLibrary, Curl.Protocol.Ftp.UnitTests]
task: BL-1976
tasks: [BL-1976]
---
# GF-0046 - SOCKS4/5 proxies and --interface are never used in process: the request goes straight to the server and their exit codes (97, 7, 45) never arise

## Summary

Curl differs from upstream curl in behaviour: SOCKS4/5 proxies and --interface are never used in process: the request goes straight to the server and their exit codes (97, 7, 45) never arise.

## Evidence

Every item expects 'upstream test<N> passes'. test702/703: '<verify><errorcode>: expected exit code 97, got 7'. test704/705: expected exit code 7, got 52. test716/729: expected exit code 97, got 52. test728 (SOCKS5h with -L): expected the end, got 'GET / HTTP/1.1'. test1084/1085 (--interface with a non-existing name): expected exit code 45, got 7. test713/714/715 (FTP through SOCKS5, an HTTP tunnel or both, with --connect-to) do not finish within 20 seconds. SOCKS (Curl.Networking.UnitLibrary's SOCKS handshakes) and the --interface bind live in TcpConnector, which the gap tool's InProcessCurl call never builds. 702, 703, 704, 705, 716, 728, 729, 1084 and 1085 are listed as passing in Curl.Conformance.UnitTests/PassingUpstreamCases.txt; 713, 714 and 715 are not. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- "$env:LOCALAPPDATA/Curl/gap/upstream/8.21.0/tests/data" C:/Temp/gap/raw.json 702,704,716,728,1084,713

## Suggestion

Re-measure after the InProcessCurl rewiring of behaviour:in-process-runner-bypasses-tcp-connector. Then fix in Curl.Networking.UnitLibrary (TcpConnector and its SOCKS5 and HTTP-tunnel chain) whatever still keeps an ftp:// transfer through --proxy socks5://, --proxytunnel or --preproxy with --connect-to (test713-715) from finishing. Include its passive data connection, which must take the same proxy path. Pin it in Curl.Networking.UnitTests.

## Measurements

- 2026-10-10_0657: 12 of 12 items are gaps.
- 2026-10-11_0936: 0 of 12 items are gaps.
- 2026-10-11_1950: 0 of 12 items are gaps.
- 2026-10-12_0951: 0 of 12 items are gaps.
- 2026-10-12_2042: 0 of 12 items are gaps.
- 2026-10-13_1406: 0 of 12 items are gaps.
- 2026-10-14_0904: 0 of 12 items are gaps.
- 2026-10-15_0304: 0 of 12 items are gaps.
- 2026-10-15_0543: 0 of 12 items are gaps.
- 2026-10-15_0751: 0 of 12 items are gaps.
- 2026-10-15_1657: 0 of 12 items are gaps.
- 2026-10-17_2225: 0 of 12 items are gaps.
- 2026-10-19_0804: 0 of 12 items are gaps.
- 2026-10-19_1329: 0 of 12 items are gaps.
- 2026-10-22_0148: 0 of 12 items are gaps.
- 2026-10-23_1637: 0 of 12 items are gaps.
- 2026-10-25_1542: 0 of 12 items are gaps.
- 2026-10-30_2103: 0 of 12 items are gaps.
- 2026-10-31_1828: 0 of 12 items are gaps.
- 2026-11-02_0859: 0 of 12 items are gaps.
- 2026-11-03_1616: 0 of 12 items are gaps.
- 2026-11-14_0201: 0 of 12 items are gaps.
- 2026-11-15_1929: 0 of 12 items are gaps.
- 2026-12-02_1655: 0 of 12 items are gaps.
- 2026-12-03_1440: 0 of 12 items are gaps.
- 2026-12-03_1618: 0 of 12 items are gaps.
- 2026-12-03_1909: 0 of 12 items are gaps.
- 2026-12-03_2150: 0 of 12 items are gaps.
- 2026-12-06_1618: 0 of 12 items are gaps.
- 2026-12-06_1744: 0 of 12 items are gaps.
- 2026-12-11_1627: 0 of 12 items are gaps.
- 2026-12-11_1826: 0 of 12 items are gaps.
- 2026-12-16_1923: 0 of 12 items are gaps.
- 2026-12-17_1320: 0 of 12 items are gaps.
- 2026-12-18_1134: 0 of 12 items are gaps.
- 2026-12-18_2049: 0 of 12 items are gaps.
- 2026-12-28_2044: 0 of 12 items are gaps.
- 2026-12-31_0906: 0 of 12 items are gaps.

## Log

- 2026-10-10_0657: Opened by gap-behaviour.
- 2026-10-10_0756: Filed BL-1976.
- 2026-10-11_0936: Closed: run 2026-10-11_0936 measured every item as match or excluded.
