---
id: AF-1107
title: No test pins an SMB range that starts exactly at the file's size
auditor: quality
severity: High
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: quality:Extended/Protocols/Smb/Curl.Extended.Protocol.Smb.UnitLibrary/SmbReadWindow.cs:Resolve-ge:surviving-mutant
reproduction: mutation Extended/Protocols/Smb/Curl.Extended.Protocol.Smb.UnitLibrary/SmbReadWindow.cs:60:>=
task: BL-7649
tasks: BL-7649
found: 2026-12-30
found-at: 5fd42a007a198f5149f144b147922c76a2b0bf26
scorecard: 2026-12-30_1323.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1107 - No test pins an SMB range that starts exactly at the file's size

## Summary

High finding from the quality auditor at `Extended/Protocols/Smb/Curl.Extended.Protocol.Smb.UnitLibrary/SmbReadWindow.cs:60`: No test pins an SMB range that starts exactly at the file's size.

## Evidence

Location: `Extended/Protocols/Smb/Curl.Extended.Protocol.Smb.UnitLibrary/SmbReadWindow.cs:60`

`range.FirstBytePosition!.Value >= size` survives as `> size`. A range whose first byte equals the file size would then succeed with exit 0 and no bytes instead of failing with exit 33 (RangeError). The only test of the refusal uses byte 20 of an 11-byte file, well past the boundary.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Invoke-MutationTest.ps1 -Site Extended/Protocols/Smb/Curl.Extended.Protocol.Smb.UnitLibrary/SmbReadWindow.cs:60:>= -Member Resolve -ExcludeBaselineFailures -TimeoutSeconds 600
```

- Expected: killed
- Actual: survived

## Re-audits

## Log

- 2026-12-30: filed proposed.
- 2026-12-30: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
