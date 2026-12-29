---
id: AF-1077
title: ReportCountersReset_OnASinkThatDoesNotImplementIt_ReportsNothingElse asserts only that its own object is not null
auditor: quality
severity: Low
status: proposed
reason:
key: quality:Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests/TransferProgressCountersResetTests.cs:ReportCountersReset_OnASinkThatDoesNotImplementIt_ReportsNothingElse:weak-assertion
reproduction: none
task: none
tasks:
found: 2026-12-28
found-at: cebcce45dba0a59ce9b1352300ba3ca5cf758279
scorecard: 2026-12-28_1510.md
duplicate-of:
closed:
closed-how:
closed-by:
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

## Log

- 2026-12-28: filed proposed.
