---
id: BL-6836
title: Close GF-0134: --ntlm and --proxy-ntlm are accepted by Curl but refused by the NTLM-less Windows reference build
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Cli.UnitLibrary, Curl.Cli.UnitTests]
requirement: none
created: 2026-12-16
completed:
---
# BL-6836 — Close GF-0134: --ntlm and --proxy-ntlm are accepted by Curl but refused by the NTLM-less Windows reference build

## Goal

Curl behaves as curl 8.24.0 does for every item of gap finding GF-0134 (--ntlm and --proxy-ntlm are accepted by Curl but refused by the NTLM-less Windows reference build), so a later gap analysis measures each of `options:--ntlm`, `options:--proxy-ntlm`, `options:--proxy-ntlm:no-form` as `match`.

## Context

- Finding: GF-0134, filed by the gap analysis office (ADR-0433).
- Area: options. Severity: Medium. Introduced in: 7.10.6.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `options:--ntlm`, `options:--proxy-ntlm`, `options:--proxy-ntlm:no-form`.
- Targeted curl version: 8.24.0 (Gap/Baselines/target.json).
- Yardstick: `docs/cmdline-opts/*.md` in the curl 8.24.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

curl --ntlm: expected 'exit 2: curl: option --ntlm: the installed libcurl version does not support this | curl: try 'curl --help' for more information', actual 'exit 2: curl: (2) no URL specified | curl: try 'curl --help' or 'curl --manual' for more information'. curl --proxy-ntlm and curl --no-proxy-ntlm: the same refusal expected, no URL error actual. Reproduce from the repository root: powershell -NoProfile -File Gap\Tools\Measure-OptionGap.ps1 -OutFile $env:TEMP\options.json

Suggestion, copied from the finding:

The Windows reference is built without NTLM and refuses --ntlm and --proxy-ntlm as unsupported by libcurl. Curl implements NTLM by hand (ADR-0156). Curl.Cli.UnitLibrary already has a Schannel-build refusal path (CurlCommandRunnerSchannelBuildRefusalTests): extend it to these options, or record them as intended differences in Gap/Baselines/option-exclusions.json by an ADR. Upstream: docs/cmdline-opts/ntlm.md and proxy-ntlm.md. Keep `--ai-help` right for the options this changes (CLAUDE.md).

## Acceptance criteria

- [ ] `options:--ntlm`: Curl answers what curl 8.24.0 answers, `exit 2: curl: option --ntlm: the installed libcurl version does not support this | curl: try 'curl --help' or 'curl --manual' for more information`, so the item measures `match`.
- [ ] `options:--proxy-ntlm`: Curl answers what curl 8.24.0 answers, `exit 2: curl: option --proxy-ntlm: the installed libcurl version does not support this | curl: try 'curl --help' or 'curl --manual' for more information`, so the item measures `match`.
- [ ] `options:--proxy-ntlm:no-form`: Curl answers what curl 8.24.0 answers, `exit 2: curl: option --no-proxy-ntlm: the installed libcurl version does not support this | curl: try 'curl --help' or 'curl --manual' for more information`, so the item measures `match`.
- [ ] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [ ] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 89341942 76508a4f 523dfc40 1fd5de8c 28346828.
