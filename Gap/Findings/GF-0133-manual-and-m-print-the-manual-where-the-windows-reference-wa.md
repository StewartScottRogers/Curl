---
id: GF-0133
title: --manual and -M print the manual where the Windows reference warns the built-in manual is disabled
area: options
platform: windows
key: options:manual-disabled-warning
severity: Medium
status: closed
scope: target
introduced-in: 5.2
opened: 2026-12-11_1627
closed: 2026-12-11_1826
regression: false
items: [options:--manual, options:--manual:alias]
touches: [Curl.Cli.UnitLibrary, Curl.Cli.UnitTests, Curl.Console, Curl.Console.UnitTests]
task:
tasks: []
---
# GF-0133 - --manual and -M print the manual where the Windows reference warns the built-in manual is disabled

## Summary

Curl differs from upstream curl in options: --manual and -M print the manual where the Windows reference warns the built-in manual is disabled.

## Evidence

curl --manual: expected 'exit 0: Warning: built-in manual was disabled at build-time', actual 'exit 0' (no warning). curl -M: the same. Reproduce from the repository root: powershell -NoProfile -File Gap\Tools\Measure-OptionGap.ps1 -OutFile $env:TEMP\options.json

## Suggestion

The reference (Git for Windows curl, manual disabled) writes 'Warning: built-in manual was disabled at build-time' and exits 0; Curl prints its embedded manual (ADR-0069). Decide per platform in the --manual handler of Curl.Cli.UnitLibrary: emit that warning on Windows, or record the difference as intended in Gap/Baselines/option-exclusions.json by an ADR. Keep it consistent with options:help-hint-mentions-manual. Upstream: docs/cmdline-opts/manual.md. Keep `--ai-help` right for the options this changes (CLAUDE.md).

## Measurements

- 2026-12-11_1627: 2 of 2 items are gaps.
- 2026-12-11_1826: 0 of 2 items are gaps.
- 2026-12-16_1923: 0 of 2 items are gaps.
- 2026-12-17_1320: 0 of 2 items are gaps.
- 2026-12-18_1134: 0 of 2 items are gaps.
- 2026-12-18_2049: 0 of 2 items are gaps.
- 2026-12-28_2044: 0 of 2 items are gaps.
- 2026-12-31_0906: 0 of 2 items are gaps.

## Log

- 2026-12-11_1627: Opened by gap-options.
- 2026-12-11_1826: Closed: run 2026-12-11_1826 measured every item as match or excluded on windows.
