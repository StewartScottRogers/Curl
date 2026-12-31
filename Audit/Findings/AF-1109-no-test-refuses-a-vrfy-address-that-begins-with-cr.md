---
id: AF-1109
title: No test refuses a VRFY address that begins with CR or LF
auditor: quality
severity: High
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: quality:Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpCommandTransfer.cs:IsRefusedVerifyAddress-ge:surviving-mutant
reproduction: mutation Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpCommandTransfer.cs:207:>=
task: BL-7651
tasks: BL-7651
found: 2026-12-30
found-at: 5fd42a007a198f5149f144b147922c76a2b0bf26
scorecard: 2026-12-30_1323.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1109 - No test refuses a VRFY address that begins with CR or LF

## Summary

High finding from the quality auditor at `Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpCommandTransfer.cs:207`: No test refuses a VRFY address that begins with CR or LF.

## Evidence

Location: `Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpCommandTransfer.cs:207`

`recipient.AsSpan().IndexOfAny('\r', '\n') >= 0` survives as `> 0`. A recipient whose first character is CR or LF would then be sent in VRFY, which injects a command, instead of failing with exit 43. The test rows are `a@b\r\nDELE x` and `a@b\nDELE x`, both with the line break in the middle.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Invoke-MutationTest.ps1 -Site Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpCommandTransfer.cs:207:>= -Member IsRefusedVerifyAddress -ExcludeBaselineFailures -TimeoutSeconds 600
```

- Expected: killed
- Actual: survived

## Re-audits

## Log

- 2026-12-30: filed proposed.
- 2026-12-30: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
