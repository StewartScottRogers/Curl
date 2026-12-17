---
id: BL-6764
title: --variable and --expand-data: unescaped braces, byte ranges on stdin and on environment variables
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [CommandLine/Cli/Curl.Cli.UnitLibrary/VariableExpansion.cs, CommandLine/Cli/Curl.Cli.UnitLibrary/VariableDefinition.cs, CommandLine/Cli/Curl.Cli.UnitLibrary/VariableFunctions.cs, CommandLine/Cli/Curl.Cli.UnitTests, Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6764 - --variable and --expand-data: unescaped braces, byte ranges on stdin and on environment variables

## Goal

Variables follow curl 8.24.0: `\{{` is a literal brace pair, byte ranges apply to environment variables, and a range on stdin reads only up to its end, so test428, test786, test790 and test2194 pass.

## Context

This is ADR-1641 step 3 (curl 8.24.0), filed by BL-6748. Upstream fixes: `var: unescape literal braces without a variable substitution [424]`, `var: honor byte ranges when importing environment variables [425]` and `tool: stop reading stdin at the end of a variable range [374]`.

Measured: test428 (changed) sends `Content-Length: 68`, upstream 67 for `--expand-data \{{FUNVALUE}}` (the body ends `7{{}}&{{FUNVALUE}}`). test786: `--variable "name[5-15]@-" --variable "next[0-2]@-" --expand-data '{{name}}|{{next}}'` must send `e first Mon|day` (Content-Length 15), Curl sends 12. test790: `--variable "%TEST_RANGE[5-9]"` with `TEST_RANGE=abcdefghijklmnop` must expand `{{TEST_RANGE}}` to `fghij` (body `56789:fghij`, length 11), Curl sends 22. test2194 (new): a byte range imported from a missing environment variable must exit 2; Curl exits 0.

## Acceptance criteria

- [x] test428, test786, test790 and test2194 pass (exit code 2 for the missing variable with a range, bytes as above).
- [x] Cases 428, 786, 790 and 2194 are added to `Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt`.
- [x] `curl --ai-help` still describes `--variable` and `--expand-*` correctly.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the behaviour without the upstream case (ADR-0482).
- [x] `powershell -NoProfile -File Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates, `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

varexpand now counts an unescaped `\{{` as a replacement (var.c 8.24.0 sets `added`); an imported environment value is cut to its byte range; the range is read before the not-set check, so `%NAME[1-]` exits 2; `name[a-b]@-` reads stdin only up to the range end through the new `IDataFileReader.ReadStandardInputUpTo` (default keeps a prefix of all of stdin; `DiskDataFileReader` and the Console recorder forward it). Known edge: Windows text-mode CRLF conversion is applied after reading the raw range bytes. Libcurl.UnitTests TextAndInfo_ManagedEngine_AgreeWithCurlVOnTheRunningPlatform fails on origin independently (BL-6757 -V triple vs the local curl).

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 1b42772c fd26e1f3 d650f0ca 095c3e65 b1ad44ec.
- 2026-12-16: Doing -> Done. All four upstream cases pass; gates green
