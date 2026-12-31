---
id: GF-0134
title: --ntlm and --proxy-ntlm are accepted by Curl but refused by the NTLM-less Windows reference build
area: options
platform: windows
key: options:ntlm-refused-by-reference-build
severity: Medium
status: closed
scope: target
introduced-in: 7.10.6
opened: 2026-12-11_1627
closed: 2026-12-17_1320
regression: true
items: [options:--ntlm, options:--proxy-ntlm, options:--proxy-ntlm:no-form]
touches: [Curl.Cli.UnitLibrary, Curl.Cli.UnitTests]
task: BL-6836
tasks: [BL-6836]
---
# GF-0134 - --ntlm and --proxy-ntlm are accepted by Curl but refused by the NTLM-less Windows reference build

## Summary

Curl differs from upstream curl in options: --ntlm and --proxy-ntlm are accepted by Curl but refused by the NTLM-less Windows reference build.

## Evidence

curl --ntlm: expected 'exit 2: curl: option --ntlm: the installed libcurl version does not support this | curl: try 'curl --help' for more information', actual 'exit 2: curl: (2) no URL specified | curl: try 'curl --help' or 'curl --manual' for more information'. curl --proxy-ntlm and curl --no-proxy-ntlm: the same refusal expected, no URL error actual. Reproduce from the repository root: powershell -NoProfile -File Gap\Tools\Measure-OptionGap.ps1 -OutFile $env:TEMP\options.json

## Suggestion

The Windows reference is built without NTLM and refuses --ntlm and --proxy-ntlm as unsupported by libcurl. Curl implements NTLM by hand (ADR-0156). Curl.Cli.UnitLibrary already has a Schannel-build refusal path (CurlCommandRunnerSchannelBuildRefusalTests): extend it to these options, or record them as intended differences in Gap/Baselines/option-exclusions.json by an ADR. Upstream: docs/cmdline-opts/ntlm.md and proxy-ntlm.md. Keep `--ai-help` right for the options this changes (CLAUDE.md).

## Measurements

- 2026-12-11_1627: 3 of 3 items are gaps.
- 2026-12-11_1826: 0 of 3 items are gaps.
- 2026-12-16_1923: 3 of 3 items are gaps.
- 2026-12-17_1320: 0 of 3 items are gaps.
- 2026-12-18_1134: 0 of 3 items are gaps.
- 2026-12-18_2049: 0 of 3 items are gaps.
- 2026-12-28_2044: 0 of 3 items are gaps.
- 2026-12-31_0906: 0 of 3 items are gaps.

## Log

- 2026-12-11_1627: Opened by gap-options.
- 2026-12-11_1826: Closed: run 2026-12-11_1826 measured every item as match or excluded on windows.
- 2026-12-16_1923: Reopened as a regression: run 2026-12-16_1923 measured options:--ntlm, options:--proxy-ntlm, options:--proxy-ntlm:no-form as gap again on windows.
- 2026-12-16_2109: Filed BL-6836.
- 2026-12-17_1320: Closed: run 2026-12-17_1320 measured every item as match or excluded on windows.
