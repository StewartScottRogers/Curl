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
completed: 2026-12-17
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

- [x] `options:--ntlm`: Curl answers what curl 8.24.0 answers, `exit 2: curl: option --ntlm: the installed libcurl version does not support this | curl: try 'curl --help' or 'curl --manual' for more information`, so the item measures `match`.
- [x] `options:--proxy-ntlm`: Curl answers what curl 8.24.0 answers, `exit 2: curl: option --proxy-ntlm: the installed libcurl version does not support this | curl: try 'curl --help' or 'curl --manual' for more information`, so the item measures `match`.
- [x] `options:--proxy-ntlm:no-form`: Curl answers what curl 8.24.0 answers, `exit 2: curl: option --no-proxy-ntlm: the installed libcurl version does not support this | curl: try 'curl --help' or 'curl --manual' for more information`, so the item measures `match`.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

2026-12-16 (lane 5): NOT a Curl defect; the gap measurement left extensions on. Evidence:
- Curl.Console built from work/dark-factory, run by hand: with `CURL_EXTENSIONS=0`, `--ntlm`, `--proxy-ntlm` and `--no-proxy-ntlm` each answer exit 2, `curl: option <name>: the installed libcurl version does not support this` + `curl: try 'curl --help' or 'curl --manual' for more information`, byte for byte what the Windows reference (PortableGit 2.98.0-rc2 ucrt64 curl 8.24.0) answers. With the variable unset they are accepted and answer `curl: (2) no URL specified`, exactly the finding's "actual": the Curl.Extension.Ntlm extension (BL-6744, ADR-1642/1644) re-enables them by design.
- Gap side: `Gap/Tools/GapProbeFunctions.ps1` `Invoke-GapRun` clears the child's environment (`$startInfo.EnvironmentVariables.Clear()`) and keeps only PATH, SystemRoot, TEMP, TMP, DOTNET_ROOT*, the home variables and the caller's `-Environment`. Nothing under `Gap/` sets `CURL_EXTENSIONS` (git grep finds none), so the candidate runs with extensions on, although the gap office measures curl's own behaviour (ADR-0999: extensions never change what curl does and `CURL_EXTENSIONS=0` turns them off).
- Minimal Gap-side fix (Gap/ is read-only for lanes; an interactive session on the `gap` branch): in `Invoke-GapRun`, after the home-variable loop and before the caller's `$Environment` loop, add `$kept['CURL_EXTENSIONS'] = '0'` (the reference curl ignores it, so it can apply to both runs), plus a line in the probe self-test that the echoed environment holds `CURL_EXTENSIONS=0`. Then re-measure options, protocols, features and the other areas: any other finding whose only difference is an extension (extended schemes, `--ai-help`, extra options) should close the same way.
- No Curl code change is needed, so the task stays in Doing for an interactive session to decide (the finding closes only on re-measure, ADR-0433 decision 5).

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 89341942 76508a4f 523dfc40 1fd5de8c 28346828.
- 2026-12-17: Doing -> Done. GF-0134 closed by gap run 2026-12-17_1320
