---
id: BL-6350
title: Fix AF-1000: No test pins the -v line for a CONNECT refused with status 400 under -f; statusCode < 400 can become <= 400
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Networking.UnitLibrary]
requirement: none
created: 2026-12-04
completed: 2026-12-04
---
# BL-6350 — Fix AF-1000: No test pins the -v line for a CONNECT refused with status 400 under -f; statusCode < 400 can become <= 400

## Goal

The defect the audit office reported as AF-1000 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1000 (High, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Curl.Networking.UnitLibrary/TcpConnector.ProxyTunnelFailure.cs:28`

Location: `Curl.Networking.UnitLibrary/TcpConnector.ProxyTunnelFailure.cs:28`

ReportRefusal: 'if (!target.FailsOnHttpErrorStatus || statusCode < 400) { target.Events.ReportInfo(refused); } else if (!authenticationProblem) { ReportInfo($"The requested URL returned error: {statusCode}"); }'. Mutating '<' to '<=' survived the whole Curl.Networking.UnitTests run (seed 554158): with -f and a 400 CONNECT reply the mutant writes 'CONNECT tunnel failed, response 400' where curl writes 'The requested URL returned error: 400', so stderr bytes change and no test covers the 400 boundary.

Reproduction: the audit office's mutation test changed `Curl.Networking.UnitLibrary/TcpConnector.ProxyTunnelFailure.cs line 28` as the evidence above describes (the mutant operator is `<`), and every test still passed. Check it by hand, not with the audit tools: make that one change, run the library's `.UnitTests` project, see a test fail, and revert the change. The audit office reruns its mutation test on the re-audit.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] With the mutant the evidence describes applied by hand at `Curl.Networking.UnitLibrary/TcpConnector.ProxyTunnelFailure.cs line 28`, at least one fast test fails, and with it reverted they all pass; Notes name the test that kills it.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

Killed by the two added DataRows (-f 400 and -f 399) of TcpConnectorTests.ConnectAsync_RefusedConnect_ReportsCurlsLineAfterTheReplyHead; with `<=` the 400 row fails.

## Log

- 2026-12-04: Created.
- 2026-12-04: Backlog -> Doing. lane work Criteria at claim: 6e8ce2bc 9742157d.
- 2026-12-04: Doing -> Done. mutant killed / assertion pinned; build, fast tests and quality clean
