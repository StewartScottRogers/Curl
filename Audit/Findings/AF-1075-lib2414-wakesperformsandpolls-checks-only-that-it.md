---
id: AF-1075
title: Lib2414_WakesPerformsAndPolls checks only that it polled
auditor: quality
severity: Medium
status: closed
reason: Re-audit 2026-12-30_1323.md: the reproduction no longer reproduces.
key: quality:Conformance/LibTest/Curl.Conformance.LibTest.UnitTests/Lib2308To2504Tests.cs:Lib2414_WakesPerformsAndPolls:name-lies
reproduction: none
task: BL-7568
tasks: BL-7568
found: 2026-12-28
found-at: cebcce45dba0a59ce9b1352300ba3ca5cf758279
scorecard: 2026-12-28_1510.md
duplicate-of:
closed: 2026-12-30
closed-how: reliable-reaudit
closed-by: 2026-12-30_1323.md
---
# AF-1075 - Lib2414_WakesPerformsAndPolls checks only that it polled

## Summary

Medium finding from the quality auditor at `Conformance/LibTest/Curl.Conformance.LibTest.UnitTests/Lib2308To2504Tests.cs:602`: Lib2414_WakesPerformsAndPolls checks only that it polled.

## Evidence

Location: `Conformance/LibTest/Curl.Conformance.LibTest.UnitTests/Lib2308To2504Tests.cs:602`

The body asserts Assert.AreEqual(0, result.ExitCode); and Assert.IsTrue(polled);. Lib2414.TestAsync calls multi.Wakeup() and multi.PerformAsync() before the poll and discards their codes, so deleting either call would pass, although the wakeup is the point of the upstream program.

## Reproduction

Run from the repository root:

```powershell
Select-String -Path Conformance/LibTest/Curl.Conformance.LibTest.UnitTests/Lib2308To2504Tests.cs -Pattern 'Lib2414_' -SimpleMatch -Context 0,11
```

- Expected: Assertions that the wakeup and the perform happened, in order.
- Actual: Only the exit code 0 and polled are asserted.

## Re-audits

- 2026-12-30 | 2026-12-30_1323.md | reproduces: no | The test now asserts the calls in order: "perform after 1 wakeup", "poll after 1 wakeup".

## Log

- 2026-12-28: filed proposed.
- 2026-12-28: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
- 2026-12-30: accepted -> closed. Re-audit 2026-12-30_1323.md: the reproduction no longer reproduces.
