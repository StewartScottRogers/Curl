---
id: GF-0110
title: --proxy-anyauth gives up after a Digest CONNECT draws a second 407 offering Basic, instead of retrying with Basic
area: behaviour
platform: windows
key: behaviour:proxy-anyauth-no-basic-retry-after-digest-407
severity: High
status: closed
scope: target
introduced-in:
opened: 2026-12-02_1655
closed: 2026-12-03_1440
regression: false
items: [behaviour:test2824]
touches: [Curl.Networking.UnitLibrary, Curl.Networking.UnitTests]
task: BL-6263
tasks: [BL-6263]
---
# GF-0110 - --proxy-anyauth gives up after a Digest CONNECT draws a second 407 offering Basic, instead of retrying with Basic

## Summary

Curl differs from upstream curl in behaviour: --proxy-anyauth gives up after a Digest CONNECT draws a second 407 offering Basic, instead of retrying with Basic.

## Evidence

test2824 (--proxytunnel --proxy-anyauth; first 407 Digest with a 4000-byte chunked body, then 407 'Proxy-Authenticate: Basic' with Content-Length 0, then 403): <verify><protocol> differs at byte 471 (line 12): expected a third "CONNECT test.remote.example.com.2824:1024 HTTP/1.1" with "Proxy-Authorization: Basic dGVzdHVzZXI6dGVzdHBhc3M=", got "[DISCONNECT]". Upstream expects exit 7. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- <release>/tests/data $env:TEMP/raw.json 2824

## Suggestion

In Curl.Networking.UnitLibrary, TcpConnector.ProxyChallenge.cs and TcpConnector.ProxyAuthorization.cs: under --proxy-anyauth, when a 407 answers an authenticated CONNECT and offers a scheme not yet tried (Basic after Digest), send one more CONNECT on the same kept-alive connection with that scheme. Then end with exit 7 on the final 403, as curl 8.23.0 does.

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
- 2026-12-02_1821: Filed BL-6263.
- 2026-12-03_1440: Closed: run 2026-12-03_1440 measured every item as match or excluded on windows.
