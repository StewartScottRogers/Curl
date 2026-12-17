---
id: BL-6844
title: Close GF-0145: --tls-max default after a minimum TLS version is refused with exit 2
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Cli.UnitLibrary, Curl.Cli.UnitTests]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6844 — Close GF-0145: --tls-max default after a minimum TLS version is refused with exit 2

## Goal

Curl behaves as curl 8.24.0 does for every item of gap finding GF-0145 (--tls-max default after a minimum TLS version is refused with exit 2), so a later gap analysis measures each of `behaviour:test3240` as `match`.

## Context

- Finding: GF-0145, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: High. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `behaviour:test3240`.
- Targeted curl version: 8.24.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.24.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

test3240 (--tlsv1.2 --tls-max default on an http:// URL): expected 'reference curl exits 0; stdout 0 bytes: ', actual '<verify><protocol> differs at byte 0 (line 1): expected "GET /3240 HTTP/1.1\r\n", got the end'. Out of process Curl exits 2 with 'curl: --tls-max set lower than minimum accepted version' and 'curl: option --tls-max: is badly used here', and sends nothing. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- "$env:LOCALAPPDATA/Curl/gap/upstream/8.24.0/tests/data" "$env:TEMP/raw.json" 3240

Suggestion, copied from the finding:

In Curl.Cli.UnitLibrary, change CommandLineOptionTable.SetMaximumTlsVersion to compare the ceiling with MinimumTlsVersion only when the value is not 'default' (a null maximum). Today '(maximum ?? SslProtocols.None) < minimum' counts default as below everything. curl 8.24.0's src/tool_getparam.c adds that condition ('if(!err && config->ssl_version_max && ...'). Correct the doc comments on that method and on CommandLineRefusal.MaximumTlsVersionBelowMinimum, and check --ai-help's --tls-max text. The current behaviour is explained by ADR-0138, which measured curl 8.21.0 refusing it; amend that row.

## Acceptance criteria

- [x] `behaviour:test3240`: Curl answers what curl 8.24.0 answers, `reference curl exits 0; stdout 0 bytes: `, so the item measures `match`.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

SetMaximumTlsVersion compares the ceiling with the minimum only when it is set (not default), as curl 8.24.0; test3240 added to the ratchet; ADR-0138 row amended; tests moved from refused to accepted. Cli tests, Conformance tests green; Measure-CodeQuality Curl.Cli.UnitLibrary 0 failing. --ai-help text does not mention the refusal.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: db369f7d 1fd5de8c 28346828.
- 2026-12-16: Doing -> Done. Closed
