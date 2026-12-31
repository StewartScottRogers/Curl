---
id: BL-7658
title: Fix AF-1116: No engine test separates a timed-out handshake from other failures after the TCP connect
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitLibrary/ConnectionEndPointRecorder.FailedHandshake.cs]
requirement: none
created: 2026-12-30
completed: 2026-12-30
---
# BL-7658 — Fix AF-1116: No engine test separates a timed-out handshake from other failures after the TCP connect

## Goal

The defect the audit office reported as AF-1116 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1116 (Medium, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Transfer/Engine/Curl.Engine.UnitLibrary/ConnectionEndPointRecorder.FailedHandshake.cs:41`

Location: `Transfer/Engine/Curl.Engine.UnitLibrary/ConnectionEndPointRecorder.FailedHandshake.cs:41`

`connect.ExitCode == CurlExitCode.OperationTimedOut && connect.IsTcpConnectedBeforeFailure` survives with `||`. Any failure marked as having had its TCP connection open, such as a refused proxy CONNECT, would then be recorded as a failed TLS handshake when it carries connect timings. Those timings feed %{time_namelookup} and %{time_connect}. The engine's tests use only an exit 28 failure with the mark set, where both forms agree.

Reproduction: the audit office's mutation test changed `Transfer/Engine/Curl.Engine.UnitLibrary/ConnectionEndPointRecorder.FailedHandshake.cs line 41` as the evidence above describes (the mutant operator is `&&`), and every test still passed. Check it by hand, not with the audit tools: make that one change, run the library's `.UnitTests` project, see a test fail, and revert the change. The audit office reruns its mutation test on the re-audit.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] With the mutant the evidence describes applied by hand at `Transfer/Engine/Curl.Engine.UnitLibrary/ConnectionEndPointRecorder.FailedHandshake.cs line 41`, at least one fast test fails, and with it reverted they all pass; Notes name the test that kills it.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

- Commit 66bc946585. Added Ext097Tests.RecordFailedHandshake_OtherFailureOverAnOpenTcpConnection_RecordsNothing, the test that kills it; with line 41's && changed to || by hand it fails, reverted it passes. Engine unit tests 3928 passed, 7 skipped.

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: 1d354d6f 9742157d.
- 2026-12-30: Doing -> Done. Build and fast tests passed in CI run 52873976784.
