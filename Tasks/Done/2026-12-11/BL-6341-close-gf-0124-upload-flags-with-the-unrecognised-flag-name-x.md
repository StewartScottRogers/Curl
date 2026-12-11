---
id: BL-6341
title: Close GF-0124: --upload-flags with the unrecognised flag name x is answered 'is unknown', which the docs-fallback probe counts as an unknown option
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Cli.UnitLibrary, Curl.Cli.UnitTests]
requirement: none
created: 2026-12-03
completed: 2026-12-11
---
# BL-6341 — Close GF-0124: --upload-flags with the unrecognised flag name x is answered 'is unknown', which the docs-fallback probe counts as an unknown option

## Goal

Curl behaves as curl 8.23.0 does for every item of gap finding GF-0124 (--upload-flags with the unrecognised flag name x is answered 'is unknown', which the docs-fallback probe counts as an unknown option), so a later gap analysis measures each of `options:--upload-flags` as `match`.

## Context

- Finding: GF-0124, filed by the gap analysis office (ADR-0433).
- Area: options. Severity: Medium. Introduced in: 8.13.0.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `options:--upload-flags`.
- Targeted curl version: 8.23.0 (Gap/Baselines/target.json).
- Yardstick: `docs/cmdline-opts/*.md` in the curl 8.23.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

Measurement: expected 'not: curl: option --upload-flags: is unknown', actual 'exit 2: curl: option --upload-flags: is unknown | curl: try 'curl --help' or 'curl --manual' for more information'. Reproduce from the repository root: powershell -NoProfile -File Gap\Tools\Measure-OptionGap.ps1 -OutFile $env:TEMP\options.json (the item's probe is: curl --upload-flags x). Curl does know the option: CommandLineOptionTable registers upload-flags, and SetUploadFlags deliberately refuses any item other than answered, deleted, draft, flagged or seen (optionally after '-') as unknown. The run recorded no reference (docs fallback). Analyst's extra probe of C:\Windows\System32\curl.exe (curl 8.23.0, Schannel): '--upload-flags x' and an empty value print 'curl: option --upload-flags: is unknown' and exit 2; '--upload-flags seen' and '--upload-flags answered,-seen' print 'curl: (2) no URL specified' and exit 2.

Suggestion, copied from the finding:

Do not change how Curl.Cli.UnitLibrary's CommandLineOptionTable.SetUploadFlags refuses an unrecognised flag name: curl 8.23.0 refuses x the same way. Confirm against curl 8.23.0 that --upload-flags x, an empty value, seen and answered,-seen answer as Curl does, make sure Curl.Cli.UnitTests (CommandLineMailOptionTests) pins those four cases, and update the 'curl 8.21.0' wording in SetUploadFlags' doc comments if 8.23.0 is confirmed. The gap itself comes from the measurement: the probe needs a valid flag name such as seen for <flags>, or a matching 8.23.0 reference, which is gap office work in an interactive session and not part of this task. Keep --ai-help right for the options this changes (CLAUDE.md).

## Acceptance criteria

- [x] `options:--upload-flags`: Curl answers what curl 8.23.0 answers, `not: curl: option --upload-flags: is unknown`, so the item measures `match`.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

Re-measured 2026-12-11 on origin/work/dark-factory 1e7806f605 (no code change): CURL_GAP_REFERENCE_CURL=C:\Windows\System32\curl.exe (curl 8.23.0 Schannel), powershell -NoProfile -File Gap\Tools\Measure-OptionGap.ps1 -OutFile C:\Temp\gapt\options.json. With a real 8.23.0 reference the probe curl --upload-flags x answers exit 2 "curl: option --upload-flags: is unknown" on both binaries; the only text difference is that this reference build lacks the built-in manual, so its help line omits " or 'curl --manual'" (the same difference as on every option item). options:--upload-flags expected=[exit 2: curl: option --upload-flags: is unknown | curl: try 'curl --help' for more information] actual=[exit 2: curl: option --upload-flags: is unknown | curl: try 'curl --help' or 'curl --manual' for more information] ; options:--upload-flags:argument expected=[exit 2: curl: option --upload-flags: requires parameter | curl: try 'curl --help' for more information] actual=[exit 2: curl: option --upload-flags: requires parameter | curl: try 'curl --help' or 'curl --manual' for more information]. The earlier gap came from a docs-fallback run with no reference.

## Log

- 2026-12-03: Created.
- 2026-12-03: Backlog -> Deferred. Not needed: gap run 2026-12-03_1618 re-measured every item of this finding as match on Windows against the curl 8.23.0 Schannel reference, and closed the finding. The gap came from run 2026-12-03_1440, whose Windows reference was Git for Windows' curl 8.22.0 (documents fallback).
- 2026-12-10: Deferred -> Backlog. Undeferred on Stewart's request (2026-12-10): work the gap findings.
- 2026-12-11: Backlog -> Doing. Criteria at claim: 84606e1a 1fd5de8c 28346828.
- 2026-12-11: Doing -> Done. Already fixed: re-measured on Windows against the 8.23.0 tests/data; no code change.
