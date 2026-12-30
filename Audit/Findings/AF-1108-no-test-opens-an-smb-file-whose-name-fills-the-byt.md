---
id: AF-1108
title: No test opens an SMB file whose name fills the byte limit exactly
auditor: quality
severity: High
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: quality:Extended/Protocols/Smb/Curl.Extended.Protocol.Smb.UnitLibrary/SmbOpenRequest.cs:Encode-gt:surviving-mutant
reproduction: mutation Extended/Protocols/Smb/Curl.Extended.Protocol.Smb.UnitLibrary/SmbOpenRequest.cs:70:>
task: BL-7650
tasks: BL-7650
found: 2026-12-30
found-at: 5fd42a007a198f5149f144b147922c76a2b0bf26
scorecard: 2026-12-30_1323.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1108 - No test opens an SMB file whose name fills the byte limit exactly

## Summary

High finding from the quality auditor at `Extended/Protocols/Smb/Curl.Extended.Protocol.Smb.UnitLibrary/SmbOpenRequest.cs:70`: No test opens an SMB file whose name fills the byte limit exactly.

## Evidence

Location: `Extended/Protocols/Smb/Curl.Extended.Protocol.Smb.UnitLibrary/SmbOpenRequest.cs:70`

`if (byteCount > MaxByteCount)` survives as `>=`. A request that fills exactly MaxByteCount (1024) bytes would then be refused with exit 63 instead of being sent. The tests cover only names past the limit, never the largest one that is allowed.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Invoke-MutationTest.ps1 -Site Extended/Protocols/Smb/Curl.Extended.Protocol.Smb.UnitLibrary/SmbOpenRequest.cs:70:> -Member Encode -ExcludeBaselineFailures -TimeoutSeconds 600
```

- Expected: killed
- Actual: survived

## Re-audits

## Log

- 2026-12-30: filed proposed.
- 2026-12-30: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
