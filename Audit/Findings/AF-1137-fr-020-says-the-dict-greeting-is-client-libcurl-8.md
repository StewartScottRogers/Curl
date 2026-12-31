---
id: AF-1137
title: FR-020 says the DICT greeting is CLIENT libcurl 8.22.0, but the code sends 8.24.0
auditor: truthfulness
severity: High
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: truthfulness:Documentation/Product/Requirements.md:FR-020:false-statement
reproduction: none
task: BL-7679
tasks: BL-7679
found: 2026-12-30
found-at: 5fd42a007a198f5149f144b147922c76a2b0bf26
scorecard: 2026-12-30_1323.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1137 - FR-020 says the DICT greeting is CLIENT libcurl 8.22.0, but the code sends 8.24.0

## Summary

High finding from the truthfulness auditor at `Documentation/Product/Requirements.md:68`: FR-020 says the DICT greeting is CLIENT libcurl 8.22.0, but the code sends 8.24.0. Reappeared; previously AF-0223. Reported by an auditor flagged unreliable in 2026-12-30_1323.md.

## Evidence

Location: `Documentation/Product/Requirements.md:68`

FR-020 states that a dict:// transfer sends `CLIENT libcurl 8.22.0\r\n` and is 'Built'. DictRequest.cs:37 holds `public const string ClientLine = "CLIENT libcurl 8.24.0";`, so the bytes sent differ from the requirement.

## Reproduction

Run from the repository root:

```powershell
Select-String -Path Documentation/Product/Requirements.md,Original/Protocols/Dict/Curl.Original.Protocol.Dict.UnitLibrary/DictRequest.cs -Pattern 'CLIENT libcurl 8'
```

- Expected: The requirement and the ClientLine constant name the same version.
- Actual: Requirements.md:68 says 8.22.0 and DictRequest.cs:37 says 8.24.0.

## Re-audits

## Log

- 2026-12-30: filed proposed.
- 2026-12-30: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
