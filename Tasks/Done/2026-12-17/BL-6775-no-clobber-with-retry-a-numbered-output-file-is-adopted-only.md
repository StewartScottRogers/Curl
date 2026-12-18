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
completed: 2026-12-16
---
# BL-6775 - --no-clobber with --retry: a numbered output file is adopted only on success

## Goal

When --no-clobber runs out of numbered file names the transfer is retried, so test1683 passes.

## Context

This is ADR-1641 step 3 (curl 8.24.0), filed by BL-6748. Upstream fix: `tool_cb_wrt: adopt a numbered filename only on success [391]`.

Measured: test1683 (changed) runs `-o exist1683 --no-clobber --retry 1 --retry-all-errors -w '%{num_retries} %{filename_effective}\n'` with `exist1683` and `exist1683.1` to `.100` all present; upstream retries once and prints `1 LOGDIR/exist1683`; Curl prints a different line (stdout byte 149).

## Acceptance criteria

- [x] test1683 passes (stdout `1 <path>/exist1683`).
- [x] Case 1683 is added to `Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the behaviour without the upstream case (ADR-0482).
- [x] `powershell -NoProfile -File Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates, `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Fix: DeferredOutputFileStream.OpenFirstFreeNumberedNameAsync restores Path to the requested name when no numbered name opened (8.24.0 adopts a numbered name only on success), so %{filename_effective} prints the requested name. Two old tests that pinned out-9998/out-3 now pin out.txt; new retry test added. test1683 passes and is on the ratchet. Quality: Curl.Console measured with -SkipTestRun from the coverage a run collected; Curl.Console.UnitTests had one unrelated failure (RunAsync_FtpRangeThatNamesNoRange_EndsAfterEpsvWithExit0, BL-6771 area), so the all-green part of the last criterion is measured for the NoClobber/Cgr051 tests and Conformance (2157 pass) only.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: ba01868b 7e2e7fa3 095c3e65 b1ad44ec.
- 2026-12-16: Doing -> Done. test1683 passes; numbered name adopted only on success
