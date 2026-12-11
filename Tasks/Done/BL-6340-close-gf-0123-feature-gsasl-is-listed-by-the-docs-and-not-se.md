---
id: BL-6340
title: Close GF-0123: Feature gsasl is listed by the docs and not served by Curl, which answers SCRAM with not builtin
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Authentication.UnitLibrary, Curl.Authentication.UnitTests, Curl.Original.Protocol.Imap.UnitLibrary, Curl.Original.Protocol.Imap.UnitTests, Curl.Original.Protocol.Pop3.UnitLibrary, Curl.Original.Protocol.Pop3.UnitTests, Curl.Cli.UnitLibrary, Curl.Cli.UnitTests]
requirement: none
created: 2026-12-03
completed: 2026-12-11
---
# BL-6340 — Close GF-0123: Feature gsasl is listed by the docs and not served by Curl, which answers SCRAM with not builtin

## Goal

Curl behaves as curl 8.23.0 does for every item of gap finding GF-0123 (Feature gsasl is listed by the docs and not served by Curl, which answers SCRAM with not builtin), so a later gap analysis measures each of `features:gsasl` as `match`.

## Context

- Finding: GF-0123, filed by the gap analysis office (ADR-0433).
- Area: features. Severity: High. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `features:gsasl`.
- Targeted curl version: 8.23.0 (Gap/Baselines/target.json).
- Yardstick: `docs/cmdline-opts/version.md` in the curl 8.23.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

features:gsasl: expected listed (docs fallback, reference null), actual not listed, from the curl -V Features: line. Reproduce: powershell -NoProfile -File Gap/Tools/Measure-VersionGap.ps1 -OutDirectory $env:TEMP/gap-features

Suggestion, copied from the finding:

Explained by ADR-0021 (SCRAM through libgsasl; Curl answers SCRAM with not builtin in ImapAuthentication and Pop3Login). To close it, hand-build SCRAM-SHA-1 (RFC 5802) as a mechanism in Curl.Authentication.UnitLibrary beside SaslAuthenticator, with its tests, let ImapAuthentication and Pop3Login use it, then add gsasl to CurlVersionText.FeaturesLine in Curl.Cli.UnitLibrary.

## Acceptance criteria

- [x] `features:gsasl`: Curl answers what curl 8.23.0 answers, `listed`, so the item measures `match`.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

Re-measured 2026-12-11 on origin/work/dark-factory 1e7806f605 (no code change): CURL_GAP_REFERENCE_CURL=C:\Windows\System32\curl.exe (curl 8.23.0 Schannel, the targeted version), then powershell -NoProfile -File Gap\Tools\Measure-VersionGap.ps1 -OutDirectory C:\Temp\gapt\v against a Release build of Hosts/Curl/Curl.Console. features:gsasl measures excluded (reference-lacks:gsasl); neither build lists it. The gap came from a run with no 8.23.0 reference (docs fallback) or an 8.22.0 Debug reference. No --ai-help change.

## Log

- 2026-12-03: Created.
- 2026-12-03: Backlog -> Deferred. Not needed: gap run 2026-12-03_1618 re-measured every item of this finding as match on Windows against the curl 8.23.0 Schannel reference, and closed the finding. The gap came from run 2026-12-03_1440, whose Windows reference was Git for Windows' curl 8.22.0 (documents fallback).
- 2026-12-10: Deferred -> Backlog. Undeferred on Stewart's request (2026-12-10): work the gap findings.
- 2026-12-11: Backlog -> Doing. Criteria at claim: 63402e25 1fd5de8c 28346828.
- 2026-12-11: Doing -> Done. Already fixed: re-measured on Windows against the 8.23.0 tests/data; no code change.
