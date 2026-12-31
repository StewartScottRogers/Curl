---
id: AF-1106
title: No test checks that SMB still sends CLOSE and TREE_DISCONNECT after a refused range or an empty append
auditor: quality
severity: High
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: quality:Extended/Protocols/Smb/Curl.Extended.Protocol.Smb.UnitLibrary/SmbFileTransfer.cs:UnusableFileSize-false:surviving-mutant
reproduction: mutation Extended/Protocols/Smb/Curl.Extended.Protocol.Smb.UnitLibrary/SmbFileTransfer.cs:182:false
task: BL-7648
tasks: BL-7648
found: 2026-12-30
found-at: 5fd42a007a198f5149f144b147922c76a2b0bf26
scorecard: 2026-12-30_1323.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1106 - No test checks that SMB still sends CLOSE and TREE_DISCONNECT after a refused range or an empty append

## Summary

High finding from the quality auditor at `Extended/Protocols/Smb/Curl.Extended.Protocol.Smb.UnitLibrary/SmbFileTransfer.cs:182`: No test checks that SMB still sends CLOSE and TREE_DISCONNECT after a refused range or an empty append.

## Evidence

Location: `Extended/Protocols/Smb/Curl.Extended.Protocol.Smb.UnitLibrary/SmbFileTransfer.cs:182`

`return (RangeRefused(windowExitCode), false);` in ReadFileAsync survives with `true`. The flag says a frame was refused, so `true` skips the CLOSE and TREE_DISCONNECT requests after a refused resume or range (exit 36 or 33). The tests check only the exit code and that no read was sent, so request bytes change unnoticed. The same mutation at line 175 in AppendFileAsync, `(Uploaded(TransferResult.Success(0), 0), false)`, also survived; its tests check only that no WRITE was sent. The tool names both members UnusableFileSize, so both sites share this one finding; both need a test.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Invoke-MutationTest.ps1 -Site Extended/Protocols/Smb/Curl.Extended.Protocol.Smb.UnitLibrary/SmbFileTransfer.cs:182:false -Member UnusableFileSize -ExcludeBaselineFailures -TimeoutSeconds 600
```

- Expected: killed
- Actual: survived

## Re-audits

## Log

- 2026-12-30: filed proposed.
- 2026-12-30: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
