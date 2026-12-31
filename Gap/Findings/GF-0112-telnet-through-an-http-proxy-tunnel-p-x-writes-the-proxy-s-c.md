---
id: GF-0112
title: telnet:// through an HTTP proxy tunnel (-p -x) writes the proxy's CONNECT reply to stdout as session data
area: behaviour
platform: windows
key: behaviour:telnet-through-proxy-tunnel-writes-connect-reply
severity: High
status: closed
scope: target
introduced-in:
opened: 2026-12-02_1655
closed: 2026-12-03_1440
regression: false
items: [behaviour:test3555]
touches: [Curl.Networking.UnitLibrary, Curl.Networking.UnitTests, Curl.Original.Protocol.Telnet.UnitLibrary, Curl.Original.Protocol.Telnet.UnitTests]
task: BL-6265
tasks: [BL-6265]
---
# GF-0112 - telnet:// through an HTTP proxy tunnel (-p -x) writes the proxy's CONNECT reply to stdout as session data

## Summary

Curl differs from upstream curl in behaviour: telnet:// through an HTTP proxy tunnel (-p -x) writes the proxy's CONNECT reply to stdout as session data.

## Evidence

test3555 (telnet://host --upload-file - -p -x http://proxy/; the proxy's <connect> reply is '200 welcome' with Content-Length: 0 and Connection: close): <verify><stdout> differs at byte 0 (line 1): expected "test3555", got "HTTP/1.1 200 welcome", "Date: ...", "Server: test-server/fake" and so on. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- <release>/tests/data $env:TEMP/raw.json 3555

## Suggestion

In Curl.Networking.UnitLibrary (TcpConnector.HttpProxyTunnel.cs and HttpProxyTunnelReply) and Curl.Original.Protocol.Telnet.UnitLibrary (TelnetProtocolHandler.ExecuteAsync), make sure a telnet transfer with --proxytunnel sends CONNECT and fully consumes the 200 reply's head before the telnet session reads. A 200 that says Connection: close must still open the tunnel, as curl 8.23.0 does. Only the telnet server's bytes reach stdout. The harness logs were not kept, so first confirm whether CONNECT was sent at all.

## Measurements

- 2026-12-02_1655: 1 of 1 items are gaps.
- 2026-12-03_1440: 0 of 1 items are gaps.
- 2026-12-03_1618: 0 of 1 items are gaps.
- 2026-12-03_1909: 0 of 1 items are gaps.
- 2026-12-03_2150: 0 of 1 items are gaps.
- 2026-12-06_1618: 0 of 1 items are gaps.
- 2026-12-06_1744: 0 of 1 items are gaps.
- 2026-12-11_1627: 0 of 1 items are gaps.
- 2026-12-11_1826: 0 of 1 items are gaps.
- 2026-12-16_1923: 0 of 1 items are gaps.
- 2026-12-17_1320: 0 of 1 items are gaps.
- 2026-12-18_1134: 0 of 1 items are gaps.
- 2026-12-18_2049: 0 of 1 items are gaps.
- 2026-12-28_2044: 0 of 1 items are gaps.
- 2026-12-31_0906: 0 of 1 items are gaps.

## Log

- 2026-12-02_1655: Opened by gap-behaviour.
- 2026-12-02_1821: Filed BL-6265.
- 2026-12-03_1440: Closed: run 2026-12-03_1440 measured every item as match or excluded on windows.
