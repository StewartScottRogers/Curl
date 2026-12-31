---
id: GF-0145
title: --tls-max default after a minimum TLS version is refused with exit 2
area: behaviour
platform: windows
key: behaviour:tls-max-default-refused-after-minimum
severity: High
status: closed
scope: target
introduced-in:
opened: 2026-12-16_1923
closed: 2026-12-17_1320
regression: false
items: [behaviour:test3240]
touches: [Curl.Cli.UnitLibrary, Curl.Cli.UnitTests]
task: BL-6844
tasks: [BL-6844]
---
# GF-0145 - --tls-max default after a minimum TLS version is refused with exit 2

## Summary

Curl differs from upstream curl in behaviour: --tls-max default after a minimum TLS version is refused with exit 2.

## Evidence

test3240 (--tlsv1.2 --tls-max default on an http:// URL): expected 'reference curl exits 0; stdout 0 bytes: ', actual '<verify><protocol> differs at byte 0 (line 1): expected "GET /3240 HTTP/1.1\r\n", got the end'. Out of process Curl exits 2 with 'curl: --tls-max set lower than minimum accepted version' and 'curl: option --tls-max: is badly used here', and sends nothing. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- "$env:LOCALAPPDATA/Curl/gap/upstream/8.24.0/tests/data" "$env:TEMP/raw.json" 3240

## Suggestion

In Curl.Cli.UnitLibrary, change CommandLineOptionTable.SetMaximumTlsVersion to compare the ceiling with MinimumTlsVersion only when the value is not 'default' (a null maximum). Today '(maximum ?? SslProtocols.None) < minimum' counts default as below everything. curl 8.24.0's src/tool_getparam.c adds that condition ('if(!err && config->ssl_version_max && ...'). Correct the doc comments on that method and on CommandLineRefusal.MaximumTlsVersionBelowMinimum, and check --ai-help's --tls-max text. The current behaviour is explained by ADR-0138, which measured curl 8.21.0 refusing it; amend that row.

## Measurements

- 2026-12-16_1923: 1 of 1 items are gaps.
- 2026-12-17_1320: 0 of 1 items are gaps.
- 2026-12-18_1134: 0 of 1 items are gaps.
- 2026-12-18_2049: 0 of 1 items are gaps.
- 2026-12-28_2044: 0 of 1 items are gaps.
- 2026-12-31_0906: 0 of 1 items are gaps.

## Log

- 2026-12-16_1923: Opened by gap-behaviour.
- 2026-12-16_2109: Filed BL-6844.
- 2026-12-17_1320: Closed: run 2026-12-17_1320 measured every item as match or excluded on windows.
