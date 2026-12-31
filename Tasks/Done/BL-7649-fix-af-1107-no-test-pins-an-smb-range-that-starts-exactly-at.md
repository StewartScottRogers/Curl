---
id: BL-7649
title: Fix AF-1107: No test pins an SMB range that starts exactly at the file's size
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Smb/Curl.Extended.Protocol.Smb.UnitLibrary/SmbReadWindow.cs]
requirement: none
created: 2026-12-30
completed: 2026-12-30
---
# BL-7649 — Fix AF-1107: No test pins an SMB range that starts exactly at the file's size

## Goal

The defect the audit office reported as AF-1107 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1107 (High, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Extended/Protocols/Smb/Curl.Extended.Protocol.Smb.UnitLibrary/SmbReadWindow.cs:60`

Location: `Extended/Protocols/Smb/Curl.Extended.Protocol.Smb.UnitLibrary/SmbReadWindow.cs:60`

`range.FirstBytePosition!.Value >= size` survives as `> size`. A range whose first byte equals the file size would then succeed with exit 0 and no bytes instead of failing with exit 33 (RangeError). The only test of the refusal uses byte 20 of an 11-byte file, well past the boundary.

Reproduction: the audit office's mutation test changed `Extended/Protocols/Smb/Curl.Extended.Protocol.Smb.UnitLibrary/SmbReadWindow.cs line 60` as the evidence above describes (the mutant operator is `>=`), and every test still passed. Check it by hand, not with the audit tools: make that one change, run the library's `.UnitTests` project, see a test fail, and revert the change. The audit office reruns its mutation test on the re-audit.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] With the mutant the evidence describes applied by hand at `Extended/Protocols/Smb/Curl.Extended.Protocol.Smb.UnitLibrary/SmbReadWindow.cs line 60`, at least one fast test fails, and with it reverted they all pass; Notes name the test that kills it.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

Killed by `ExecuteAsync_RangeStartingAtOrPastTheEnd_Exits33ReadsNothingAndClosesTheFile (11)`, mutant applied by hand. The test is in `SmbResumeAndRangeTests.cs`, committed with BL-7648. Smb.UnitTests: 266 passed, 10 skipped.

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: 6115cce5 9742157d.
- 2026-12-30: Doing -> Done. Build and fast tests passed in CI run 52873976784.
