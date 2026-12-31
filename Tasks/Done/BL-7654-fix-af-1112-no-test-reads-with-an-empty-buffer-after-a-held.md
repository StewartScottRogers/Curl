---
id: BL-7654
title: Fix AF-1112: No test reads with an empty buffer after a held-up write was reset
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/StreamConnection.cs]
requirement: none
created: 2026-12-30
completed: 2026-12-30
---
# BL-7654 — Fix AF-1112: No test reads with an empty buffer after a held-up write was reset

## Goal

The defect the audit office reported as AF-1112 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1112 (Medium, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Transfer/Networking/Curl.Networking.UnitLibrary/StreamConnection.cs:186`

Location: `Transfer/Networking/Curl.Networking.UnitLibrary/StreamConnection.cs:186`

`read == 0 && room > 0 && ...` survives with `room >= 0`. A read into an empty buffer always returns 0 and does not mean the stream ended; the `room > 0` guard is what tells the two apart. With the mutant such a read throws ConnectionReset, before any data still waiting is read. No test makes a zero-length read in that state.

Reproduction: the audit office's mutation test changed `Transfer/Networking/Curl.Networking.UnitLibrary/StreamConnection.cs line 186` as the evidence above describes (the mutant operator is `>`), and every test still passed. Check it by hand, not with the audit tools: make that one change, run the library's `.UnitTests` project, see a test fail, and revert the change. The audit office reruns its mutation test on the re-audit.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] With the mutant the evidence describes applied by hand at `Transfer/Networking/Curl.Networking.UnitLibrary/StreamConnection.cs line 186`, at least one fast test fails, and with it reverted they all pass; Notes name the test that kills it.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

Killed by `ReadAsync_IntoAnEmptyBufferAfterAHeldUpWriteOnAResetConnection_ReadsNothingWithoutFailing`, mutant applied by hand. Tests only. Networking.UnitTests: 8569 passed, 39 skipped.

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: 3e24ad76 9742157d.
- 2026-12-30: Doing -> Done. Build and fast tests passed in CI run 52873976784.
