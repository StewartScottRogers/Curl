---
id: AF-1110
title: No test checks that the SMTP QUIT reply read stops at the end of the line
auditor: quality
severity: Medium
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: quality:Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpKeptConnection.cs:ReadReplyLineAsync-minus1:surviving-mutant
reproduction: mutation Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpKeptConnection.cs:142:-1
task: BL-7652
tasks: BL-7652
found: 2026-12-30
found-at: 5fd42a007a198f5149f144b147922c76a2b0bf26
scorecard: 2026-12-30_1323.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1110 - No test checks that the SMTP QUIT reply read stops at the end of the line

## Summary

Medium finding from the quality auditor at `Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpKeptConnection.cs:142`: No test checks that the SMTP QUIT reply read stops at the end of the line.

## Evidence

Location: `Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpKeptConnection.cs:142`

`reply[length - 1] != (byte)'\n'` survives as `reply[length + 1]`. The mutant never sees the line end, so after a complete QUIT reply it reads again and waits until the server hangs up, the buffer fills or the read is cancelled. The tests do not notice the extra read.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Invoke-MutationTest.ps1 -Site Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpKeptConnection.cs:142:-1 -Member ReadReplyLineAsync -ExcludeBaselineFailures -TimeoutSeconds 600
```

- Expected: killed
- Actual: survived

## Re-audits

## Log

- 2026-12-30: filed proposed.
- 2026-12-30: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
