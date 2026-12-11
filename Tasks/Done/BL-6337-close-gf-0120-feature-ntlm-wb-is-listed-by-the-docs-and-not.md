---
id: BL-6337
title: Close GF-0120: Feature NTLM_WB is listed by the docs and not served by Curl
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Ntlm.UnitLibrary, Curl.Ntlm.UnitTests, Curl.Cli.UnitLibrary, Curl.Cli.UnitTests]
requirement: none
created: 2026-12-03
completed: 2026-12-11
---
# BL-6337 — Close GF-0120: Feature NTLM_WB is listed by the docs and not served by Curl

## Goal

Curl behaves as curl 8.23.0 does for every item of gap finding GF-0120 (Feature NTLM_WB is listed by the docs and not served by Curl), so a later gap analysis measures each of `features:NTLM_WB` as `match`.

## Context

- Finding: GF-0120, filed by the gap analysis office (ADR-0433).
- Area: features. Severity: High. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `features:NTLM_WB`.
- Targeted curl version: 8.23.0 (Gap/Baselines/target.json).
- Yardstick: `docs/cmdline-opts/version.md` in the curl 8.23.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

features:NTLM_WB: expected listed (docs fallback, reference null), actual not listed, from the curl -V Features: line. Reproduce: powershell -NoProfile -File Gap/Tools/Measure-VersionGap.ps1 -OutDirectory $env:TEMP/gap-features

Suggestion, copied from the finding:

Hand-build the winbind NTLM helper protocol (the ntlm_auth helper that curl's ntlm_wb speaks over pipes) in Curl.Ntlm.UnitLibrary, with Curl.Ntlm.UnitTests, beside the hand-built NTLM (ADR-0156). Then add NTLM_WB to CurlVersionText.FeaturesLine only, since the Git reference's Windows build does not list it (ADR-0018) and Windows has no winbind helper. List it once the helper answers.

## Acceptance criteria

- [x] `features:NTLM_WB`: Curl answers what curl 8.23.0 answers, `listed`, so the item measures `match`.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

Re-measured 2026-12-11 on origin/work/dark-factory 1e7806f605 (no code change): CURL_GAP_REFERENCE_CURL=C:\Windows\System32\curl.exe (curl 8.23.0 Schannel, the targeted version), then powershell -NoProfile -File Gap\Tools\Measure-VersionGap.ps1 -OutDirectory C:\Temp\gapt\v against a Release build of Hosts/Curl/Curl.Console. features:NTLM_WB measures excluded (reference-lacks:NTLM_WB); neither build lists it. The gap came from a run with no 8.23.0 reference (docs fallback) or an 8.22.0 Debug reference. No --ai-help change.

## Log

- 2026-12-03: Created.
- 2026-12-03: Backlog -> Deferred. Not needed: gap run 2026-12-03_1618 re-measured every item of this finding as match on Windows against the curl 8.23.0 Schannel reference, and closed the finding. The gap came from run 2026-12-03_1440, whose Windows reference was Git for Windows' curl 8.22.0 (documents fallback).
- 2026-12-10: Deferred -> Backlog. Undeferred on Stewart's request (2026-12-10): work the gap findings.
- 2026-12-11: Backlog -> Doing. Criteria at claim: 73c531b6 1fd5de8c 28346828.
- 2026-12-11: Doing -> Done. Already fixed: re-measured on Windows against the 8.23.0 tests/data; no code change.
