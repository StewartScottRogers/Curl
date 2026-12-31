---
id: AF-1077
title: ReportCountersReset_OnASinkThatDoesNotImplementIt_ReportsNothingElse asserts only that its own object is not null
auditor: quality
severity: Low
status: closed
reason: Re-audit 2026-12-30_1323.md: the reproduction no longer reproduces.
key: quality:Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests/TransferProgressCountersResetTests.cs:ReportCountersReset_OnASinkThatDoesNotImplementIt_ReportsNothingElse:weak-assertion
reproduction: none
task: BL-7564
tasks: BL-7564
found: 2026-12-28
found-at: cebcce45dba0a59ce9b1352300ba3ca5cf758279
scorecard: 2026-12-28_1510.md
duplicate-of:
closed: 2026-12-30
closed-how: reliable-reaudit
closed-by: 2026-12-30_1323.md
---
# AF-1077 - ReportCountersReset_OnASinkThatDoesNotImplementIt_ReportsNothingElse asserts only that its own object is not null

## Summary

Low finding from the quality auditor at `Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests/TransferProgressCountersResetTests.cs:14`: ReportCountersReset_OnASinkThatDoesNotImplementIt_ReportsNothingElse asserts only that its own object is not null.

## Evidence

Location: `Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests/TransferProgressCountersResetTests.cs:14`

The only assertion is Assert.IsNotNull(progress); on an object the test itself created. It cannot fail, and it does not check that nothing else was reported.

## Reproduction

Run from the repository root:

```powershell
Select-String -Path Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests/TransferProgressCountersResetTests.cs -Pattern 'Assert.' -SimpleMatch
```

- Expected: An assertion that the sink received no other report.
- Actual: Line 14: Assert.IsNotNull(progress);

## Re-audits

- 2026-12-30 | 2026-12-30_1323.md | reproduces: no | The test now asserts `Assert.IsEmpty(progress.Reports, ...)`.

## Log

- 2026-12-28: filed proposed.
- 2026-12-28: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
- 2026-12-30: accepted -> closed. Re-audit 2026-12-30_1323.md: the reproduction no longer reproduces.
