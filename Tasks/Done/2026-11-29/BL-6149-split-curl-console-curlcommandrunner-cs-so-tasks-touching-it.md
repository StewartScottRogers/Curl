---
id: BL-6149
title: Split Curl.Console/CurlCommandRunner.cs so tasks touching it can run in parallel
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Console/CurlCommandRunner.AbandonedBatchLibcurl.cs, Curl.Console/CurlCommandRunner.BinaryStandardOutput.cs, Curl.Console/CurlCommandRunner.BodyTransfer.cs, Curl.Console/CurlCommandRunner.CleanupFiles.cs, Curl.Console/CurlCommandRunner.CommandLineParsing.cs, Curl.Console/CurlCommandRunner.ConnectionIds.cs, Curl.Console/CurlCommandRunner.ContinueAtRefusal.cs, Curl.Console/CurlCommandRunner.cs, Curl.Console/CurlCommandRunner.DiagnosticLog.cs, Curl.Console/CurlCommandRunner.ErrorLineFormat.cs, Curl.Console/CurlCommandRunner.ErrorOutput.cs, Curl.Console/CurlCommandRunner.EtagFiles.cs, Curl.Console/CurlCommandRunner.FailureLines.cs, Curl.Console/CurlCommandRunner.Form.cs, Curl.Console/CurlCommandRunner.HeaderOutput.cs, Curl.Console/CurlCommandRunner.InformationOutput.cs, Curl.Console/CurlCommandRunner.Ipfs.cs, Curl.Console/CurlCommandRunner.Libcurl.cs, Curl.Console/CurlCommandRunner.OptionGroups.cs, Curl.Console/CurlCommandRunner.OutputFileAttributes.cs, Curl.Console/CurlCommandRunner.OutputFileName.cs, Curl.Console/CurlCommandRunner.OutputFileTransfer.cs, Curl.Console/CurlCommandRunner.OutputStreams.cs, Curl.Console/CurlCommandRunner.ParallelEnd.cs, Curl.Console/CurlCommandRunner.ParallelFatalSetup.cs, Curl.Console/CurlCommandRunner.ParallelFirstBatch.cs, Curl.Console/CurlCommandRunner.ParallelHostWait.cs, Curl.Console/CurlCommandRunner.ParallelRunSetup.cs, Curl.Console/CurlCommandRunner.ParallelSkippedTransfers.cs, Curl.Console/CurlCommandRunner.ParallelStart.cs, Curl.Console/CurlCommandRunner.ProgressMeter.cs, Curl.Console/CurlCommandRunner.ResumeRange.cs, Curl.Console/CurlCommandRunner.Retry.cs, Curl.Console/CurlCommandRunner.RunEndingFailures.cs, Curl.Console/CurlCommandRunner.SetupRefusals.cs, Curl.Console/CurlCommandRunner.StandardError.cs, Curl.Console/CurlCommandRunner.StandardOutputTransfer.cs, Curl.Console/CurlCommandRunner.StartRate.cs, Curl.Console/CurlCommandRunner.StyledOutput.cs, Curl.Console/CurlCommandRunner.ToolEasy.cs, Curl.Console/CurlCommandRunner.TraceFileOpening.cs, Curl.Console/CurlCommandRunner.Transfer.cs, Curl.Console/CurlCommandRunner.TransferEvents.cs, Curl.Console/CurlCommandRunner.TransferReport.cs, Curl.Console/CurlCommandRunner.Upload.cs, Curl.Console/CurlCommandRunner.UrlChecks.cs, Curl.Console/CurlCommandRunner.UrlGlobbing.cs, Curl.Console/CurlCommandRunner.UrlSetup.cs, Curl.Console/CurlCommandRunner.WriteOut.cs, Curl.Console/CLAUDE.md]
requirement: none
created: 2026-11-29
completed: 2026-11-29
---
# BL-6149 — Split Curl.Console/CurlCommandRunner.cs so tasks touching it can run in parallel

## Goal

`Curl.Console/CurlCommandRunner.cs` no longer serialises the tasks that touch it: each unit it holds lives in its own file, so those tasks can run in parallel lanes.

## Context

Filed by the dark factory's coordinator (ADR-0130, 2026-10-21 amendment): the board's capacity was the binding limit on -Lanes Auto two steps running while 4 ready task(s) could not start because of overlapping touches.

`task-board.ps1 hotspots` counts 5 unfinished lane-eligible tasks touching `Curl.Console/CurlCommandRunner.cs`: BL-6139, BL-6143, BL-6144, BL-6145, BL-6146. Tasks that touch the same file never run side by side, so they wait for one another.

## Acceptance criteria

- [x] The per-case or per-stand-in content of `Curl.Console/CurlCommandRunner.cs` moves into one file per unit, and each unit registers itself, so adding or changing one touches only its own file.
- [x] After the waiting tasks' `touches` (BL-6139, BL-6143, BL-6144, BL-6145, BL-6146) are narrowed to their own files by editing their front matter, `task-board.ps1 hotspots` counts fewer than 5 tasks for `Curl.Console/CurlCommandRunner.cs`.
- [x] `dotnet build` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

- Plan: a pure move. `CurlCommandRunner` became one `partial` class, `CurlCommandRunner.<Concern>.cs` per concern (49 files; the SDK compiles each, so a part registers itself). Decision and why: ADR-1504.
- Done with a throwaway PowerShell script that cut the class at member boundaries; every non-blank member and header line of the old file is in the new files exactly once (6284 lines each side, compared sorted). Unused `using` lines were removed from the analyzer's own IDE0005 report (`dotnet format` removed none).
- No new tests: no behaviour and no member changed. Fast tests pass (Curl.Console.UnitTests 3406 passed, 38 skipped); `Measure-CodeQuality.ps1 -Library Curl.Console`: 0 failing members.
- touches widened to the new files and `Curl.Console/CLAUDE.md`; no task in Doing on origin/work/dark-factory named them.
- BL-6143 to BL-6146: `touches` and the file path in each Context narrowed to the new parts. BL-6139 was already Done, so it is left as it was. `hotspots` then counted only BL-6149, which leaves the count at 0 once this is Done.

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: c133dc73 1a8b7e72 a0b49a29.
- 2026-11-29: Doing -> Done. CurlCommandRunner is one partial class with one file per concern; the waiting tasks name only their own parts
