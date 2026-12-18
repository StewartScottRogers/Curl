---
id: BL-6763
title: -w url.path and urle.path honour --path-as-is
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [CommandLine/Output/Curl.Output.UnitLibrary/TransferWriteOutVariables.cs, CommandLine/Output/Curl.Output.UnitTests, Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6763 - -w url.path and urle.path honour --path-as-is

## Goal

With --path-as-is, -w prints the URL path without removing dot segments, so test423 passes.

## Context

This is ADR-1641 step 3 (curl 8.24.0), filed by BL-6748. Upstream fix: `write-out: honor --path-as-is for url.path and urle.path [427]`.

Measured: test423 (changed) fails at stdout line 5. For `http://u22u:p22p@HOST:PORT/one/./two/../423?qqqq#ffff` with `--path-as-is` and `-w '%{url.path} %{urle.path}\n'` upstream prints `/one/./two/../423 /one/./two/../423`; Curl prints `/one/423 /one/423`. Without `--path-as-is` both stay normalised (`/one/423`). The option's value must reach the write-out renderer.

## Acceptance criteria

- [x] `curl --path-as-is -w "%{url.path} %{urle.path}\n" http://h/one/./two/../x` prints `/one/./two/../x /one/./two/../x`, and without `--path-as-is` prints `/one/x /one/x`; test423 passes.
- [x] Case 423 is added to `Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the behaviour without the upstream case (ADR-0482).
- [x] `powershell -NoProfile -File Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates, `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

$PathAsIs init property on TransferWriteOutVariables, set from options.PathAsIs in CurlCommandRunner.WriteOut; FindUrlPart parses with it. test423 passes, added to the ratchet; focused test in TransferWriteOutVariablesTests.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: db85bbd7 0b486ef6 095c3e65 b1ad44ec.
- 2026-12-16: Doing -> Done. Implemented; test423 passes
