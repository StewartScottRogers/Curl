---
id: BL-6781
title: Seconds and --rate arguments reject trailing garbage and fractional transfer counts
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [CommandLine/Cli/Curl.Cli.UnitLibrary/CommandLineNumber.cs, CommandLine/Cli/Curl.Cli.UnitTests, Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-16
completed:
---
# BL-6781 - Seconds and --rate arguments reject trailing garbage and fractional transfer counts

## Goal

`--max-time 1x`, `--retry-delay 1x`, `--connect-timeout 2abc` and `--rate 2.5/s` exit 2 as curl 8.24.0 does, so test2471 passes and unit1623's seconds parser holds.

## Context

This is ADR-1641 step 3 (curl 8.24.0), filed by BL-6748. Upstream fixes: `tool_paramhlp: reject trailing garbage in seconds arguments [146]`, `tool: reject malformed transfer counts in --rate [448]` and `tool: parse fractional seconds at millisecond precision [436]`. Upstream's `secs2ms` in 8.24.0 returns PARAM_BAD_NUMERIC (`curl: option --max-time: expected a proper numerical parameter`, exit 2) for anything after the number, and also for a `.` not followed by a digit; digits after the third decimal are dropped.

Measured with this repository's build: `--max-time 1x`, `--retry-delay 1x --retry 1` and `--connect-timeout 2abc` all run the transfer (exit 0); `CommandLineNumber.ParseSeconds` never looks at what is left after the number. `--rate 2.5/s` and `--rate 1.5/s` are accepted; test2471 (new, `--rate 2.5/s --version`) expects exit 2. unit1623 (the size and seconds parsers) has no port in the harness, so the gap run cannot see the seconds part.

## Acceptance criteria

- [ ] `curl --max-time 1x`, `--connect-timeout 2abc`, `--retry-delay 1x`, `--max-time 1.` and `--rate 2.5/s` each exit 2 with `expected a proper numerical parameter`; `--max-time 1.9999` still reads 1999 ms.
- [ ] test2471 passes.
- [ ] Case 2471 is added to `Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt`.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the behaviour without the upstream case (ADR-0482).
- [ ] `powershell -NoProfile -File Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates, `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: b69fc169 235b7530 dcb9a12f 095c3e65 b1ad44ec.
