---
id: GF-0106
title: An ftps:// transfer whose PROT P is refused carries on in plaintext instead of failing with exit 64
area: behaviour
platform: windows
key: behaviour:ftps-implicit-refused-prot-p-not-fatal
severity: High
status: closed
scope: target
introduced-in:
opened: 2026-12-02_1655
closed: 2026-12-03_1440
regression: false
items: [behaviour:test1790]
touches: [Curl.Original.Protocol.Ftp.UnitLibrary, Curl.Original.Protocol.Ftp.UnitTests]
task: BL-6259
tasks: [BL-6259]
---
# GF-0106 - An ftps:// transfer whose PROT P is refused carries on in plaintext instead of failing with exit 64

## Summary

Curl differs from upstream curl in behaviour: An ftps:// transfer whose PROT P is refused carries on in plaintext instead of failing with exit 64.

## Evidence

test1790 (--insecure ftps://host/, server replies '534 Policy denies SSL' to PROT P): <verify><protocol> differs at byte 54 (line 5): expected the end after 'PROT P', got 'PWD', 'EPSV', 'TYPE A', 'LIST', 'QUIT'. Upstream expects <errorcode> 64. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- <release>/tests/data $env:TEMP/raw.json 1790

## Suggestion

In Curl.Original.Protocol.Ftp.UnitLibrary/FtpSession.cs, have ProtectDataAsync fail a refused PROT P with exit 64 (RequestedSslLevelFailed) and no QUIT on an implicit ftps:// URL, as it already does under --ssl-reqd. Do this by treating ftps:// as FtpTlsRequirement.AllConnections wherever tlsRequirement is chosen. Keep the plaintext fallback for explicit ftp:// with --ssl.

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
- 2026-12-02_1821: Filed BL-6259.
- 2026-12-03_1440: Closed: run 2026-12-03_1440 measured every item as match or excluded on windows.
