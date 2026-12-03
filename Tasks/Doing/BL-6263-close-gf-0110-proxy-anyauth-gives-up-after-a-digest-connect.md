---
id: BL-6263
title: Close GF-0110: --proxy-anyauth gives up after a Digest CONNECT draws a second 407 offering Basic, instead of retrying with Basic
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Networking.UnitLibrary, Curl.Networking.UnitTests]
requirement: none
created: 2026-12-02
completed:
---
# BL-6263 — Close GF-0110: --proxy-anyauth gives up after a Digest CONNECT draws a second 407 offering Basic, instead of retrying with Basic

## Goal

Curl behaves as curl 8.23.0 does for every item of gap finding GF-0110 (--proxy-anyauth gives up after a Digest CONNECT draws a second 407 offering Basic, instead of retrying with Basic), so a later gap analysis measures each of `behaviour:test2824` as `match`.

## Context

- Finding: GF-0110, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: High. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `behaviour:test2824`.
- Targeted curl version: 8.23.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.23.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

test2824 (--proxytunnel --proxy-anyauth; first 407 Digest with a 4000-byte chunked body, then 407 'Proxy-Authenticate: Basic' with Content-Length 0, then 403): <verify><protocol> differs at byte 471 (line 12): expected a third "CONNECT test.remote.example.com.2824:1024 HTTP/1.1" with "Proxy-Authorization: Basic dGVzdHVzZXI6dGVzdHBhc3M=", got "[DISCONNECT]". Upstream expects exit 7. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- <release>/tests/data $env:TEMP/raw.json 2824

Suggestion, copied from the finding:

In Curl.Networking.UnitLibrary, TcpConnector.ProxyChallenge.cs and TcpConnector.ProxyAuthorization.cs: under --proxy-anyauth, when a 407 answers an authenticated CONNECT and offers a scheme not yet tried (Basic after Digest), send one more CONNECT on the same kept-alive connection with that scheme. Then end with exit 7 on the final 403, as curl 8.23.0 does.

## Acceptance criteria

- [ ] `behaviour:test2824`: Curl answers what curl 8.23.0 answers, `upstream test2824 passes`, so the item measures `match`.
- [ ] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [ ] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: 8401dd38 1fd5de8c 28346828.
