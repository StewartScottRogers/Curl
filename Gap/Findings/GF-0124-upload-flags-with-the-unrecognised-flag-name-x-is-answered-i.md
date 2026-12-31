---
id: GF-0124
title: --upload-flags with the unrecognised flag name x is answered 'is unknown', which the docs-fallback probe counts as an unknown option
area: options
platform: windows
key: options:upload-flags-invalid-probe-value
severity: Medium
status: closed
scope: target
introduced-in: 8.13.0
opened: 2026-12-03_1440
closed: 2026-12-11_1826
regression: true
items: [options:--upload-flags]
touches: [Curl.Cli.UnitLibrary, Curl.Cli.UnitTests]
task: BL-6341
tasks: [BL-6341]
---
# GF-0124 - --upload-flags with the unrecognised flag name x is answered 'is unknown', which the docs-fallback probe counts as an unknown option

## Summary

Curl differs from upstream curl in options: --upload-flags with the unrecognised flag name x is answered 'is unknown', which the docs-fallback probe counts as an unknown option.

## Evidence

Measurement: expected 'not: curl: option --upload-flags: is unknown', actual 'exit 2: curl: option --upload-flags: is unknown | curl: try 'curl --help' or 'curl --manual' for more information'. Reproduce from the repository root: powershell -NoProfile -File Gap\Tools\Measure-OptionGap.ps1 -OutFile $env:TEMP\options.json (the item's probe is: curl --upload-flags x). Curl does know the option: CommandLineOptionTable registers upload-flags, and SetUploadFlags deliberately refuses any item other than answered, deleted, draft, flagged or seen (optionally after '-') as unknown. The run recorded no reference (docs fallback). Analyst's extra probe of C:\Windows\System32\curl.exe (curl 8.23.0, Schannel): '--upload-flags x' and an empty value print 'curl: option --upload-flags: is unknown' and exit 2; '--upload-flags seen' and '--upload-flags answered,-seen' print 'curl: (2) no URL specified' and exit 2.

## Suggestion

Do not change how Curl.Cli.UnitLibrary's CommandLineOptionTable.SetUploadFlags refuses an unrecognised flag name: curl 8.23.0 refuses x the same way. Confirm against curl 8.23.0 that --upload-flags x, an empty value, seen and answered,-seen answer as Curl does, make sure Curl.Cli.UnitTests (CommandLineMailOptionTests) pins those four cases, and update the 'curl 8.21.0' wording in SetUploadFlags' doc comments if 8.23.0 is confirmed. The gap itself comes from the measurement: the probe needs a valid flag name such as seen for <flags>, or a matching 8.23.0 reference, which is gap office work in an interactive session and not part of this task. Keep --ai-help right for the options this changes (CLAUDE.md).

## Measurements

- 2026-12-03_1440: 1 of 1 items are gaps.
- 2026-12-03_1618: 0 of 1 items are gaps.
- 2026-12-03_1909: 0 of 1 items are gaps.
- 2026-12-03_2150: 0 of 1 items are gaps.
- 2026-12-06_1618: 1 of 1 items are gaps.
- 2026-12-06_1744: 0 of 1 items are gaps.
- 2026-12-11_1627: 1 of 1 items are gaps.
- 2026-12-11_1826: 0 of 1 items are gaps.
- 2026-12-16_1923: 0 of 1 items are gaps.
- 2026-12-17_1320: 0 of 1 items are gaps.
- 2026-12-18_1134: 0 of 1 items are gaps.
- 2026-12-18_2049: 0 of 1 items are gaps.
- 2026-12-28_2044: 0 of 1 items are gaps.
- 2026-12-31_0906: 0 of 1 items are gaps.

## Log

- 2026-12-03_1440: Opened by gap-options.
- 2026-12-03_1554: Filed BL-6341.
- 2026-12-03_1618: Closed: run 2026-12-03_1618 measured every item as match or excluded on windows.
- 2026-12-06_1618: Reopened as a regression: run 2026-12-06_1618 measured options:--upload-flags as gap again on windows.
- 2026-12-06_1744: Closed: run 2026-12-06_1744 measured every item as match or excluded on windows.
- 2026-12-11_1627: Reopened as a regression: run 2026-12-11_1627 measured options:--upload-flags as gap again on windows.
- 2026-12-11_1826: Closed: run 2026-12-11_1826 measured every item as match or excluded on windows.
