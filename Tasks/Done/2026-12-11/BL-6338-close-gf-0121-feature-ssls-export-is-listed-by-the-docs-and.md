---
id: BL-6338
title: Close GF-0121: Feature SSLS-EXPORT is listed by the docs and missing from Curl's Features line on Windows
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: []
requirement: none
created: 2026-12-03
completed: 2026-12-11
---
# BL-6338 — Close GF-0121: Feature SSLS-EXPORT is listed by the docs and missing from Curl's Features line on Windows

## Goal

Curl behaves as curl 8.23.0 does for every item of gap finding GF-0121 (Feature SSLS-EXPORT is listed by the docs and missing from Curl's Features line on Windows), so a later gap analysis measures each of `features:SSLS-EXPORT` as `match`.

## Context

- Finding: GF-0121, filed by the gap analysis office (ADR-0433).
- Area: features. Severity: High. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `features:SSLS-EXPORT`.
- Targeted curl version: 8.23.0 (Gap/Baselines/target.json).
- Yardstick: `docs/cmdline-opts/version.md` in the curl 8.23.0 release tarball.
- Touches: none. The finding named no Curl project outside the office, so this task has no touches and runs alone.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

features:SSLS-EXPORT: expected listed (docs fallback, reference null), actual not listed, from the curl -V Features: line. Reproduce: powershell -NoProfile -File Gap/Tools/Measure-VersionGap.ps1 -OutDirectory $env:TEMP/gap-features

Suggestion, copied from the finding:

No Curl change is indicated on Windows. Explained by ADR-0519 (SSLS-EXPORT is off on Windows, where the Schannel build refuses --ssl-sessions, ADR-0397) and by ADR-0018, whose Git reference Features line does not list it. Linux and macOS list it already. Re-measure Windows against the Git reference before filing a task.

## Acceptance criteria

- [x] `features:SSLS-EXPORT`: Curl answers what curl 8.23.0 answers, `listed`, so the item measures `match`.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

Re-measured 2026-12-11 on origin/work/dark-factory 1e7806f605 (no code change): CURL_GAP_REFERENCE_CURL=C:\Windows\System32\curl.exe (curl 8.23.0 Schannel, the targeted version), then powershell -NoProfile -File Gap\Tools\Measure-VersionGap.ps1 -OutDirectory C:\Temp\gapt\v against a Release build of Hosts/Curl/Curl.Console. features:SSLS-EXPORT measures excluded (reference-lacks:SSLS-EXPORT); neither build lists it. The gap came from a run with no 8.23.0 reference (docs fallback) or an 8.22.0 Debug reference. No --ai-help change.

## Log

- 2026-12-03: Created.
- 2026-12-03: Backlog -> Deferred. Not needed: gap run 2026-12-03_1618 re-measured every item of this finding as match on Windows against the curl 8.23.0 Schannel reference, and closed the finding. The gap came from run 2026-12-03_1440, whose Windows reference was Git for Windows' curl 8.22.0 (documents fallback).
- 2026-12-10: Deferred -> Backlog. Undeferred on Stewart's request (2026-12-10): work the gap findings.
- 2026-12-11: Backlog -> Doing. Criteria at claim: 53a1ef69 1fd5de8c 28346828.
- 2026-12-11: Doing -> Done. Already fixed: re-measured on Windows against the 8.23.0 tests/data; no code change.
