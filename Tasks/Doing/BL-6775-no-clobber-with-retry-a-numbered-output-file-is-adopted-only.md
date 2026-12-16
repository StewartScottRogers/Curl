---
id: BL-6775
title: --no-clobber with --retry: a numbered output file is adopted only on success
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/CurlCommandRunner.OutputFileTransfer.cs, Hosts/Curl/Curl.Console.UnitTests, Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-16
completed:
---
# BL-6775 - --no-clobber with --retry: a numbered output file is adopted only on success

## Goal

When --no-clobber runs out of numbered file names the transfer is retried, so test1683 passes.

## Context

This is ADR-1641 step 3 (curl 8.24.0), filed by BL-6748. Upstream fix: `tool_cb_wrt: adopt a numbered filename only on success [391]`.

Measured: test1683 (changed) runs `-o exist1683 --no-clobber --retry 1 --retry-all-errors -w '%{num_retries} %{filename_effective}\n'` with `exist1683` and `exist1683.1` to `.100` all present; upstream retries once and prints `1 LOGDIR/exist1683`; Curl prints a different line (stdout byte 149).

## Acceptance criteria

- [ ] test1683 passes (stdout `1 <path>/exist1683`).
- [ ] Case 1683 is added to `Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt`.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the behaviour without the upstream case (ADR-0482).
- [ ] `powershell -NoProfile -File Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates, `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: ba01868b 7e2e7fa3 095c3e65 b1ad44ec.
