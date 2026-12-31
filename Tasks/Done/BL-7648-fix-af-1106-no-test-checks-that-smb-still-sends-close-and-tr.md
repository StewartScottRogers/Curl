---
id: BL-7648
title: Fix AF-1106: No test checks that SMB still sends CLOSE and TREE_DISCONNECT after a refused range or an empty append
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Smb/Curl.Extended.Protocol.Smb.UnitLibrary/SmbFileTransfer.cs]
requirement: none
created: 2026-12-30
completed: 2026-12-30
---
# BL-7648 — Fix AF-1106: No test checks that SMB still sends CLOSE and TREE_DISCONNECT after a refused range or an empty append

## Goal

The defect the audit office reported as AF-1106 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1106 (High, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Extended/Protocols/Smb/Curl.Extended.Protocol.Smb.UnitLibrary/SmbFileTransfer.cs:182`

Location: `Extended/Protocols/Smb/Curl.Extended.Protocol.Smb.UnitLibrary/SmbFileTransfer.cs:182`

`return (RangeRefused(windowExitCode), false);` in ReadFileAsync survives with `true`. The flag says a frame was refused, so `true` skips the CLOSE and TREE_DISCONNECT requests after a refused resume or range (exit 36 or 33). The tests check only the exit code and that no read was sent, so request bytes change unnoticed. The same mutation at line 175 in AppendFileAsync, `(Uploaded(TransferResult.Success(0), 0), false)`, also survived; its tests check only that no WRITE was sent. The tool names both members UnusableFileSize, so both sites share this one finding; both need a test.

Reproduction: the audit office's mutation test changed `Extended/Protocols/Smb/Curl.Extended.Protocol.Smb.UnitLibrary/SmbFileTransfer.cs line 182` as the evidence above describes (the mutant operator is `false`), and every test still passed. Check it by hand, not with the audit tools: make that one change, run the library's `.UnitTests` project, see a test fail, and revert the change. The audit office reruns its mutation test on the re-audit.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] With the mutant the evidence describes applied by hand at `Extended/Protocols/Smb/Curl.Extended.Protocol.Smb.UnitLibrary/SmbFileTransfer.cs line 182`, at least one fast test fails, and with it reverted they all pass; Notes name the test that kills it.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

Line 182 mutant killed by `ExecuteAsync_ResumeFromPastTheFilesSize_Exits36AndWritesNothing` and `ExecuteAsync_RangeStartingAtOrPastTheEnd_Exits33ReadsNothingAndClosesTheFile`; line 175 mutant killed by `TransferAsync_AppendAnEmptyUpload_SendsNoWriteAndClosesTheFile`. Both applied by hand. Tests only. Smb.UnitTests: 266 passed, 10 skipped.

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: 1e79ff3a 9742157d.
- 2026-12-30: Doing -> Done. Build and fast tests passed in CI run 52873976784.
