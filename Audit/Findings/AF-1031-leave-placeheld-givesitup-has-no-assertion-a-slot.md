---
id: AF-1031
title: Leave_PlaceHeld_GivesItUp has no assertion: a slot that keeps its place hangs the test instead of failing it
auditor: quality
severity: Low
status: closed
reason: Re-audit 2026-12-28_1510.md: the reproduction no longer reproduces.
key: quality:Hosts/Curl/Curl.Console.UnitTests/ParallelHostSlotTests.cs:Leave_PlaceHeld_GivesItUp:no-assertion
reproduction: none
task: BL-6935
tasks: BL-6935
found: 2026-12-19
found-at: 2370b0128cc2bff505670b5ff81808bfc598d8c6
scorecard: 2026-12-19_0307.md
duplicate-of:
closed: 2026-12-28
closed-how: reliable-reaudit
closed-by: 2026-12-28_1510.md
---
# AF-1031 - Leave_PlaceHeld_GivesItUp has no assertion: a slot that keeps its place hangs the test instead of failing it

## Summary

Low finding from the quality auditor at `Hosts/Curl/Curl.Console.UnitTests/ParallelHostSlotTests.cs:59`: Leave_PlaceHeld_GivesItUp has no assertion: a slot that keeps its place hangs the test instead of failing it. Reported by an auditor flagged unreliable in 2026-12-19_0307.md.

## Evidence

Location: `Hosts/Curl/Curl.Console.UnitTests/ParallelHostSlotTests.cs:59`

The body awaits a waiter and asserts nothing. That the place was given up shows only by the await completing, so a regression hangs the run until the test-host timeout rather than failing with a message.

## Reproduction

Run from the repository root:

```powershell
Select-String -Path Hosts/Curl/Curl.Console.UnitTests/ParallelHostSlotTests.cs -Pattern 'Assert' -SimpleMatch
```

- Expected: A match within Leave_PlaceHeld_GivesItUp: an assertion that the waiter got the place.
- Actual: No assertion in the test's body (lines 59 onward).

## Re-audits

- 2026-12-28 | 2026-12-28_1510.md | reproduces: no | The test now asserts IsFalse and then IsTrue on the waiter.

## Log

- 2026-12-19: filed proposed.
- 2026-12-19: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
- 2026-12-28: accepted -> closed. Re-audit 2026-12-28_1510.md: the reproduction no longer reproduces.
