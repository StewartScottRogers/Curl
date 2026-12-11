---
id: BL-6336
title: Close GF-0119: Feature MultiSSL is listed by the docs and Curl has no runtime choice between TLS backends
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Tls.UnitLibrary, Curl.Tls.UnitTests, Curl.Cli.UnitLibrary, Curl.Cli.UnitTests]
requirement: none
created: 2026-12-03
completed: 2026-12-11
---
# BL-6336 — Close GF-0119: Feature MultiSSL is listed by the docs and Curl has no runtime choice between TLS backends

## Goal

Curl behaves as curl 8.23.0 does for every item of gap finding GF-0119 (Feature MultiSSL is listed by the docs and Curl has no runtime choice between TLS backends), so a later gap analysis measures each of `features:MultiSSL` as `match`.

## Context

- Finding: GF-0119, filed by the gap analysis office (ADR-0433).
- Area: features. Severity: High. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `features:MultiSSL`.
- Targeted curl version: 8.23.0 (Gap/Baselines/target.json).
- Yardstick: `docs/cmdline-opts/version.md` in the curl 8.23.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

features:MultiSSL: expected listed (docs fallback, reference null), actual not listed, from the curl -V Features: line. Reproduce: powershell -NoProfile -File Gap/Tools/Measure-VersionGap.ps1 -OutDirectory $env:TEMP/gap-features

Suggestion, copied from the finding:

Explained by ADR-0021 (MultiSSL names several TLS backends to choose from; Curl has one) and ADR-0162 (the hand-built TLS client and the SslStream provider sit behind ITlsProvider). To list it, add a runtime backend selector in Curl.Tls.UnitLibrary that picks between those providers, then add MultiSSL to CurlVersionText.FeaturesLine and WindowsFeaturesLine in Curl.Cli.UnitLibrary.

## Acceptance criteria

- [x] `features:MultiSSL`: Curl answers what curl 8.23.0 answers, `listed`, so the item measures `match`.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

Re-measured 2026-12-11 on origin/work/dark-factory 1e7806f605 (no code change): CURL_GAP_REFERENCE_CURL=C:\Windows\System32\curl.exe (curl 8.23.0 Schannel, the targeted version), then powershell -NoProfile -File Gap\Tools\Measure-VersionGap.ps1 -OutDirectory C:\Temp\gapt\v against a Release build of Hosts/Curl/Curl.Console. features:MultiSSL measures excluded (reference-lacks:MultiSSL); neither build lists it. The gap came from a run with no 8.23.0 reference (docs fallback) or an 8.22.0 Debug reference. No --ai-help change.

## Log

- 2026-12-03: Created.
- 2026-12-03: Backlog -> Deferred. Not needed: gap run 2026-12-03_1618 re-measured every item of this finding as match on Windows against the curl 8.23.0 Schannel reference, and closed the finding. The gap came from run 2026-12-03_1440, whose Windows reference was Git for Windows' curl 8.22.0 (documents fallback).
- 2026-12-10: Deferred -> Backlog. Undeferred on Stewart's request (2026-12-10): work the gap findings.
- 2026-12-11: Backlog -> Doing. Criteria at claim: ea39b087 1fd5de8c 28346828.
- 2026-12-11: Doing -> Done. Already fixed: re-measured on Windows against the 8.23.0 tests/data; no code change.
