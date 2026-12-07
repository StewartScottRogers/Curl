---
id: BL-6351
title: Fix AF-1001: No fast test checks that only loopback connects on Windows lose their SYN retransmissions
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Networking.UnitLibrary]
requirement: none
created: 2026-12-04
completed: 2026-12-04
---
# BL-6351 — Fix AF-1001: No fast test checks that only loopback connects on Windows lose their SYN retransmissions

## Goal

The defect the audit office reported as AF-1001 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1001 (Medium, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Curl.Networking.UnitLibrary/TcpDialer.cs:315`

Location: `Curl.Networking.UnitLibrary/TcpDialer.cs:315`

'if (!OperatingSystem.IsWindows() || !RefusesAtOnceOnWindows(endPoint.Address)) { return; }' mutated to '&&' survived. With the mutant every Windows connect, not only loopback, gets SIO_TCP_INITIAL_RTO with no retransmissions, and off Windows a loopback connect calls the Windows-only IOControl. The method is [ExcludeFromCodeCoverage] as a thin socket adapter, so no unit test reaches this decision.

Reproduction: the audit office's mutation test changed `Curl.Networking.UnitLibrary/TcpDialer.cs line 315` as the evidence above describes (the mutant operator is `||`), and every test still passed. Check it by hand, not with the audit tools: make that one change, run the library's `.UnitTests` project, see a test fail, and revert the change. The audit office reruns its mutation test on the re-audit.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] With the mutant the evidence describes applied by hand at `Curl.Networking.UnitLibrary/TcpDialer.cs line 315`, at least one fast test fails, and with it reverted they all pass; Notes name the test that kills it.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

The decision moved out of the uncovered adapter into TcpDialer.StopsSynRetransmissions(isWindows, address); killed by Cgr189Tests.StopsSynRetransmissions_OnlyAPlainLoopbackOnWindows (with `||` four rows fail).

## Log

- 2026-12-04: Created.
- 2026-12-04: Backlog -> Doing. lane work Criteria at claim: 0683c3cd 9742157d.
- 2026-12-04: Doing -> Done. mutant killed / assertion pinned; build, fast tests and quality clean
