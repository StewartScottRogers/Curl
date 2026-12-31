---
id: BL-7650
title: Fix AF-1108: No test opens an SMB file whose name fills the byte limit exactly
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Smb/Curl.Extended.Protocol.Smb.UnitLibrary/SmbOpenRequest.cs]
requirement: none
created: 2026-12-30
completed: 2026-12-30
---
# BL-7650 — Fix AF-1108: No test opens an SMB file whose name fills the byte limit exactly

## Goal

The defect the audit office reported as AF-1108 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1108 (High, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Extended/Protocols/Smb/Curl.Extended.Protocol.Smb.UnitLibrary/SmbOpenRequest.cs:70`

Location: `Extended/Protocols/Smb/Curl.Extended.Protocol.Smb.UnitLibrary/SmbOpenRequest.cs:70`

`if (byteCount > MaxByteCount)` survives as `>=`. A request that fills exactly MaxByteCount (1024) bytes would then be refused with exit 63 instead of being sent. The tests cover only names past the limit, never the largest one that is allowed.

Reproduction: the audit office's mutation test changed `Extended/Protocols/Smb/Curl.Extended.Protocol.Smb.UnitLibrary/SmbOpenRequest.cs line 70` as the evidence above describes (the mutant operator is `>`), and every test still passed. Check it by hand, not with the audit tools: make that one change, run the library's `.UnitTests` project, see a test fail, and revert the change. The audit office reruns its mutation test on the re-audit.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] With the mutant the evidence describes applied by hand at `Extended/Protocols/Smb/Curl.Extended.Protocol.Smb.UnitLibrary/SmbOpenRequest.cs line 70`, at least one fast test fails, and with it reverted they all pass; Notes name the test that kills it.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

Killed by `SmbOpenRequestTests.Encode_PathFillingTheByteLimit_IsEncoded`, mutant applied by hand. Tests only. Smb.UnitTests: 266 passed, 10 skipped.

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: c579511e 9742157d.
- 2026-12-30: Doing -> Done. Build and fast tests passed in CI run 52873976784.
