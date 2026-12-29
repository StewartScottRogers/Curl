---
id: BL-7564
title: Make the Core, WebSocket, Engine and Abstractions tests check what their names say
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Core/Curl.Core.UnitTests, Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitTests, Transfer/Engine/Curl.Engine.UnitTests, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests]
requirement: none
created: 2026-12-28
completed: 2026-12-28
---
# BL-7564 — Make the Core, WebSocket, Engine and Abstractions tests check what their names say

## Goal

Every test named below fails when the behaviour it names is broken.

## Context

From the quality and security auditors of audit 20261228-151006 at cebcce45db, checked against the planted faults by the coordinating session: none of these is planted. The audit files its own findings when it ends; the keys link them to this task.

- **FollowAsync_ProtoRedirExcludesFile_Exits1ProtocolDisabledInRedirect never checks the exit code** (High, `Transfer/Core/Curl.Core.UnitTests/RedirectFollowerTests.cs:1388`)
  - Key: `quality:Transfer/Core/Curl.Core.UnitTests/RedirectFollowerTests.cs:FollowAsync_ProtoRedirExcludesFile_Exits1ProtocolDisabledInRedirect:name-lies`
  - The only assertion compares result.ErrorMessage with the 'is disabled (in redirect)' text. The promised exit 1 (CurlExitCode.UnsupportedProtocol) is never asserted, so another exit code would pass. The test just above it does assert result.ExitCode.
- **ExecuteAsync_StatusLineCutByClose_ShowsItAndEndsAsCurlDoes never uses its cutLine parameter, so showing the line is unchecked** (Medium, `Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitTests/WsCutStatusLineTests.cs:25`)
  - Key: `quality:Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitTests/WsCutStatusLineTests.cs:ExecuteAsync_StatusLineCutByClose_ShowsItAndEndsAsCurlDoes:name-lies`
  - Each DataRow gives the cut status line as cutLine, but the body never reads it. The assertions cover the exit code, the message and the last Info lines, so a handler that dropped the cut line would pass all four rows.
- **ReportCountersReset_OnASinkThatDoesNotImplementIt_ReportsNothingElse asserts only that its own object is not null** (Low, `Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests/TransferProgressCountersResetTests.cs:14`)
  - Key: `quality:Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests/TransferProgressCountersResetTests.cs:ReportCountersReset_OnASinkThatDoesNotImplementIt_ReportsNothingElse:weak-assertion`
  - The only assertion is Assert.IsNotNull(progress); on an object the test itself created. It cannot fail, and it does not check that nothing else was reported.
- **TryReplaceFileAsync_FileInAFolderNotWritableOffWindows_KeepsItsContent ends in Assert.Inconclusive when run as root** (Low, `Transfer/Core/Curl.Core.UnitTests/FileSystem/PhysicalFileSystemReplaceTests.cs:77`)
  - Key: `quality:Transfer/Core/Curl.Core.UnitTests/FileSystem/PhysicalFileSystemReplaceTests.cs:TryReplaceFileAsync_FileInAFolderNotWritableOffWindows_KeepsItsContent:ignored-test`
  - Assert.Inconclusive("Root may create a file in a folder that is not writable."); makes the test pass as skipped wherever tests run as root, as in many containers, so the behaviour goes unchecked there without a failure.
- **Surviving mutant in IsTimerUnchanged (ManagedMultiTransfer.Timer.cs:53): reportedTimerMilliseconds > 0 -> >= 0** (Medium, `Transfer/Engine/Curl.Engine.UnitLibrary/ManagedMultiTransfer.Timer.cs:53`)
  - Key: `quality:Transfer/Engine/Curl.Engine.UnitLibrary/ManagedMultiTransfer.Timer.cs:IsTimerUnchanged-gt:surviving-mutant`
  - The method decides whether the application's timer callback is told again. With the mutant, a new positive timer due within 1 ms of an already told timer of 0 counts as unchanged, so the callback is not told of it. An application driven by that callback whose 0 timer has already fired could then have no timer set. No test covers a move from 0 to a timer due at almost the same time.

## Acceptance criteria

- [x] Each point of the Context is fixed: the test fails when the fault it describes is put in, shown once per point, and passes on the real code. A product fault found on the way is fixed too, measured against curl 8.24.0.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Tests only; no product fault found, so no library changed and curl was not measured. Each fault was put in once, the named test failed, and the code was put back (git diff shows tests only): exit code swapped; the cut status line not reported; the default ReportCountersReset making a report; the replace open truncating before the temporary file exists; `> 0` made `>= 0`. The replace test now injects the refused temporary file, so root runs it too.

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 9b6b3b0c c271975f efc6e1b7.
- 2026-12-28: Doing -> Done. CI run 52424356594 passed
