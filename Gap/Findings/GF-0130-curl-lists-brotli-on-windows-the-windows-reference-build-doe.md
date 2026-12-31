---
id: GF-0130
title: Curl lists brotli on Windows; the Windows reference build does not
area: features
platform: windows
key: features:brotli-not-in-reference
severity: Medium
status: closed
scope: target
introduced-in:
opened: 2026-12-11_1627
closed: 2026-12-11_1826
regression: false
items: [features:brotli]
touches: [Curl.Cli.UnitLibrary, Curl.Cli.UnitTests]
task:
tasks: []
---
# GF-0130 - Curl lists brotli on Windows; the Windows reference build does not

## Summary

Curl differs from upstream curl in features: Curl lists brotli on Windows; the Windows reference build does not.

## Evidence

features:brotli: expected "not listed", actual "listed" (curl -V Features: line). The reference version line has no brotli token and its Features line lacks brotli. Curl's WindowsFeaturesLine lists it (CommandLine/Cli/Curl.Cli.UnitLibrary/CurlVersionText.cs:59). Reproduce: powershell -NoProfile -File Gap\Tools\Measure-VersionGap.ps1 -OutDirectory $env:TEMP\gap

## Suggestion

Remove brotli from WindowsFeaturesLine in CommandLine/Cli/Curl.Cli.UnitLibrary/CurlVersionText.cs (line 59) and update the Curl.Cli.UnitTests assertions that pin that line. Annotation: explained by ADR-0018, whose recorded reference (mingw 8.21.0, brotli 1.2.0) listed brotli; this run's reference does not. ADR-0021's table marks brotli as implemented (HttpContentDecoder decodes br), so this conflicts with ADR-0021; see notes.

## Measurements

- 2026-12-11_1627: 1 of 1 items are gaps.
- 2026-12-11_1826: 0 of 1 items are gaps.
- 2026-12-16_1923: 0 of 1 items are gaps.
- 2026-12-17_1320: 0 of 1 items are gaps.
- 2026-12-18_1134: 0 of 1 items are gaps.
- 2026-12-18_2049: 0 of 1 items are gaps.
- 2026-12-28_2044: 0 of 1 items are gaps.
- 2026-12-31_0906: 0 of 1 items are gaps.

## Log

- 2026-12-11_1627: Opened by gap-features.
- 2026-12-11_1826: Closed: run 2026-12-11_1826 measured every item as match or excluded on windows.
