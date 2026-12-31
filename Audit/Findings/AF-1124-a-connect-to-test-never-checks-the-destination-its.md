---
id: AF-1124
title: A --connect-to test never checks the destination its name promises
auditor: quality
severity: Low
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: quality:Transfer/Networking/Curl.Networking.UnitTests/FitnessStd390Tests.cs:Map_WithPunycodeEntryAndUnicodeUrlTypedHost_SendsTheConnectionToTheDestination:weak-assertion
reproduction: none
task: BL-7666
tasks: BL-7666
found: 2026-12-30
found-at: 5fd42a007a198f5149f144b147922c76a2b0bf26
scorecard: 2026-12-30_1323.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1124 - A --connect-to test never checks the destination its name promises

## Summary

Low finding from the quality auditor at `Transfer/Networking/Curl.Networking.UnitTests/FitnessStd390Tests.cs:43`: A --connect-to test never checks the destination its name promises.

## Evidence

Location: `Transfer/Networking/Curl.Networking.UnitTests/FitnessStd390Tests.cs:43`

The entry maps to 127.0.0.1:9, but the only assertion is `Assert.IsTrue(destination.IsMapped);`. A mapping to a wrong host or port would pass. The sibling test in the same file does check 127.0.0.1.

## Reproduction

Run from the repository root:

```powershell
Select-String -Path Transfer/Networking/Curl.Networking.UnitTests/FitnessStd390Tests.cs -Pattern 'Map_WithPunycodeEntryAndUnicodeUrlTypedHost_SendsTheConnectionToTheDestination' -Context 0,8
```

- Expected: The mapped host and port are asserted.
- Actual: Only IsMapped is asserted.

## Re-audits

## Log

- 2026-12-30: filed proposed.
- 2026-12-30: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
