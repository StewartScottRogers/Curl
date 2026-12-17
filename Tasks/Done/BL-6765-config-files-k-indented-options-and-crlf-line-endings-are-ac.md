---
id: BL-6765
title: Config files (-K): indented options and CRLF line endings are accepted, skipped lines count in line numbers
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [CommandLine/Cli/Curl.Cli.UnitLibrary/ConfigFileSyntax.cs, CommandLine/Cli/Curl.Cli.UnitTests, Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6765 - Config files (-K): indented options and CRLF line endings are accepted, skipped lines count in line numbers

## Goal

A config file read with -K accepts leading blanks and CRLF line ends, and its warnings give the true line number, so test430 and test459 pass.

## Context

This is ADR-1641 step 3 (curl 8.24.0), filed by BL-6748. Upstream fixes: `tool_parsecfg: accept indented options and CRLF line endings again [128]` and `tool_parsecfg: count skipped lines in config file line numbers [26]`.

Measured: test430 (changed: the third -K file indents `--next`, `url`, `header` and `data` with spaces and tabs and ends every line CRLF) sends no requests; upstream sends `POST /4300001`, `/4300002` and `/4300003`. test459 (changed): the warning `Option 'data' uses argument with unquoted whitespace. This may cause side-effects. Consider double quotes.` must name `config:4` (the option is on line 4 after blank and comment lines); Curl names line 1.

## Acceptance criteria

- [x] test430 passes (three POSTs, exit 0) and test459 passes (stderr names `config:4`).
- [x] Cases 430 and 459 are added to `Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the behaviour without the upstream case (ADR-0482).
- [x] `powershell -NoProfile -File Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates, `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Ported curl 8.24.0 tool_parsecfg.c: every line read is counted (skipped ones too); leading ISSPACE skipped, whitespace-only lines skipped; option ends at any ISSPACE or separator. Cases 430 and 459 added to the ratchet; focused tests in Curl.Cli.UnitTests.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: d94f5262 0afd6129 095c3e65 b1ad44ec.
- 2026-12-16: Doing -> Done. Ported curl 8.24.0 config line handling; cases 430, 459 pass
