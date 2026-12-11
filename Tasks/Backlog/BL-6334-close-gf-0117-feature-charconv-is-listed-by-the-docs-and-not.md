---
id: BL-6334
title: Close GF-0117: Feature CharConv is listed by the docs and not served by Curl
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.CharConv.UnitLibrary, Curl.CharConv.UnitTests, Curl.Cli.UnitLibrary, Curl.Cli.UnitTests]
requirement: none
created: 2026-12-03
completed:
---
# BL-6334 — Close GF-0117: Feature CharConv is listed by the docs and not served by Curl

## Goal

Curl behaves as curl 8.23.0 does for every item of gap finding GF-0117 (Feature CharConv is listed by the docs and not served by Curl), so a later gap analysis measures each of `features:CharConv` as `match`.

## Context

- Finding: GF-0117, filed by the gap analysis office (ADR-0433).
- Area: features. Severity: High. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `features:CharConv`.
- Targeted curl version: 8.23.0 (Gap/Baselines/target.json).
- Yardstick: `docs/cmdline-opts/version.md` in the curl 8.23.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

features:CharConv: expected listed (docs fallback, reference null), actual not listed, from the curl -V Features: line. Reproduce: powershell -NoProfile -File Gap/Tools/Measure-VersionGap.ps1 -OutDirectory $env:TEMP/gap-features

Suggestion, copied from the finding:

Explained by ADR-0021: CharConv is EBCDIC host conversion and Curl runs only on ASCII hosts. To list it, hand-build the ASCII and EBCDIC conversion in a new Curl.CharConv.UnitLibrary with its Curl.CharConv.UnitTests, use it where the protocols convert text, then add CharConv to CurlVersionText.FeaturesLine and WindowsFeaturesLine in Curl.Cli.UnitLibrary.

## Acceptance criteria

- [ ] `features:CharConv`: Curl answers what curl 8.23.0 answers, `listed`, so the item measures `match`.
- [ ] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [ ] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

## Log

- 2026-12-03: Created.
- 2026-12-03: Backlog -> Deferred. Not needed: gap run 2026-12-03_1618 re-measured every item of this finding as match on Windows against the curl 8.23.0 Schannel reference, and closed the finding. The gap came from run 2026-12-03_1440, whose Windows reference was Git for Windows' curl 8.22.0 (documents fallback).
- 2026-12-10: Deferred -> Backlog. Undeferred on Stewart's request (2026-12-10): work the gap findings.
