---
id: GF-0128
title: Curl lists NTLM on Windows; the Windows reference build does not
area: features
platform: windows
key: features:ntlm-not-in-reference
severity: Medium
status: closed
scope: target
introduced-in:
opened: 2026-12-11_1627
closed: 2026-12-11_1826
regression: false
items: [features:NTLM]
touches: [Curl.Cli.UnitLibrary, Curl.Cli.UnitTests]
task:
tasks: []
---
# GF-0128 - Curl lists NTLM on Windows; the Windows reference build does not

## Summary

Curl differs from upstream curl in features: Curl lists NTLM on Windows; the Windows reference build does not.

## Evidence

features:NTLM: expected "not listed", actual "listed" (curl -V Features: line). The reference Features line lacks NTLM. Curl's WindowsFeaturesLine lists it (CommandLine/Cli/Curl.Cli.UnitLibrary/CurlVersionText.cs:59). Reproduce: powershell -NoProfile -File Gap\Tools\Measure-VersionGap.ps1 -OutDirectory $env:TEMP\gap

## Suggestion

Remove NTLM from WindowsFeaturesLine in CommandLine/Cli/Curl.Cli.UnitLibrary/CurlVersionText.cs (line 59) and update the Curl.Cli.UnitTests assertions that pin that line. Annotation: explained by ADR-0018, which recorded a reference (mingw 8.21.0) that listed NTLM; this run's reference does not. ADR-0021 says to list features Curl implements, and NTLM is implemented (ADR-0181), so this conflicts with ADR-0021; see notes.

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
