---
id: BL-6259
title: Close GF-0106: An ftps:// transfer whose PROT P is refused carries on in plaintext instead of failing with exit 64
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Original.Protocol.Ftp.UnitLibrary, Curl.Original.Protocol.Ftp.UnitTests]
requirement: none
created: 2026-12-02
completed:
---
# BL-6259 — Close GF-0106: An ftps:// transfer whose PROT P is refused carries on in plaintext instead of failing with exit 64

## Goal

Curl behaves as curl 8.23.0 does for every item of gap finding GF-0106 (An ftps:// transfer whose PROT P is refused carries on in plaintext instead of failing with exit 64), so a later gap analysis measures each of `behaviour:test1790` as `match`.

## Context

- Finding: GF-0106, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: High. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `behaviour:test1790`.
- Targeted curl version: 8.23.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.23.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

test1790 (--insecure ftps://host/, server replies '534 Policy denies SSL' to PROT P): <verify><protocol> differs at byte 54 (line 5): expected the end after 'PROT P', got 'PWD', 'EPSV', 'TYPE A', 'LIST', 'QUIT'. Upstream expects <errorcode> 64. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- <release>/tests/data $env:TEMP/raw.json 1790

Suggestion, copied from the finding:

In Curl.Original.Protocol.Ftp.UnitLibrary/FtpSession.cs, have ProtectDataAsync fail a refused PROT P with exit 64 (RequestedSslLevelFailed) and no QUIT on an implicit ftps:// URL, as it already does under --ssl-reqd. Do this by treating ftps:// as FtpTlsRequirement.AllConnections wherever tlsRequirement is chosen. Keep the plaintext fallback for explicit ftp:// with --ssl.

## Acceptance criteria

- [ ] `behaviour:test1790`: Curl answers what curl 8.23.0 answers, `upstream test1790 passes`, so the item measures `match`.
- [ ] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [ ] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: 73eaa478 1fd5de8c 28346828.
