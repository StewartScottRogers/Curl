---
id: BL-7568
title: Find every test whose name promises an exit code it never checks
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitTests, Conformance/LibTest/Curl.Conformance.LibTest.UnitTests]
requirement: none
created: 2026-12-28
completed:
---
# BL-7568 — Find every test whose name promises an exit code it never checks

## Goal

Every test named below fails when the behaviour it names is broken.

## Context

From the quality and security auditors of audit 20261228-151006 at cebcce45db, checked against the planted faults by the coordinating session: none of these is planted. The audit files its own findings when it ends; the keys link them to this task.

- **ExecuteAsync_SizeFromTheOpeningReply_WritesItAllAndFailsWith18 never checks the exit code** (High, `Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitTests/FitnessStd543Tests.cs:38`)
  - Key: `quality:Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitTests/FitnessStd543Tests.cs:ExecuteAsync_SizeFromTheOpeningReply_WritesItAllAndFailsWith18:name-lies`
  - The body asserts run.Result.ErrorMessage and run.OutputText only. The promised 18 (CurlExitCode.PartialFile) is not asserted, though the sibling test above compares the whole TransferResult.Failure(CurlExitCode.PartialFile, ...).
- **Lib2414_WakesPerformsAndPolls checks only that it polled** (Medium, `Conformance/LibTest/Curl.Conformance.LibTest.UnitTests/Lib2308To2504Tests.cs:602`)
  - Key: `quality:Conformance/LibTest/Curl.Conformance.LibTest.UnitTests/Lib2308To2504Tests.cs:Lib2414_WakesPerformsAndPolls:name-lies`
  - The body asserts Assert.AreEqual(0, result.ExitCode); and Assert.IsTrue(polled);. Lib2414.TestAsync calls multi.Wakeup() and multi.PerformAsync() before the poll and discards their codes, so deleting either call would pass, although the wakeup is the point of the upstream program.

## Acceptance criteria

- [ ] Each point of the Context is fixed: the test fails when the fault it describes is put in, shown once per point, and passes on the real code. A product fault found on the way is fixed too, measured against curl 8.24.0.
- [ ] All `*.UnitTests` projects are searched for the same pattern (a name with Exit, Exits, FailsWith or RefusedWith and a number or an error, and no assertion on the exit code). Each hit in a project no other lane's task touches is fixed; the others are listed in Notes with file and line.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 9b6b3b0c 199340ef c271975f efc6e1b7.
