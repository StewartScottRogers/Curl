---
id: AF-1032
title: WaitAsync_AfterDecideWithNobodyWaiting_ReturnsAtOnce never checks the "at once" it names
auditor: quality
severity: Low
status: closed
reason: Re-audit 2026-12-28_1510.md: the reproduction no longer reproduces.
key: quality:Transfer/Networking/Curl.Networking.UnitTests/MultiplexingNegotiationTests.cs:WaitAsync_AfterDecideWithNobodyWaiting_ReturnsAtOnce:no-assertion
reproduction: none
task: BL-6936
tasks: BL-6936
found: 2026-12-19
found-at: 2370b0128cc2bff505670b5ff81808bfc598d8c6
scorecard: 2026-12-19_0307.md
duplicate-of:
closed: 2026-12-28
closed-how: reliable-reaudit
closed-by: 2026-12-28_1510.md
---
# AF-1032 - WaitAsync_AfterDecideWithNobodyWaiting_ReturnsAtOnce never checks the "at once" it names

## Summary

Low finding from the quality auditor at `Transfer/Networking/Curl.Networking.UnitTests/MultiplexingNegotiationTests.cs:46`: WaitAsync_AfterDecideWithNobodyWaiting_ReturnsAtOnce never checks the "at once" it names. Reported by an auditor flagged unreliable in 2026-12-19_0307.md.

## Evidence

Location: `Transfer/Networking/Curl.Networking.UnitTests/MultiplexingNegotiationTests.cs:46`

The test has no assertion. It only awaits the wait with .WaitAsync(TimeSpan.FromSeconds(30)), so a WaitAsync that blocks for up to 30 seconds after Decide still passes. The name promises an immediate return, which an Assert.IsTrue(task.IsCompletedSuccessfully) before awaiting would check.

## Reproduction

Run from the repository root:

```powershell
Select-String -Path Transfer/Networking/Curl.Networking.UnitTests/MultiplexingNegotiationTests.cs -Pattern 'TimeSpan.FromSeconds(30)' -SimpleMatch
```

- Expected: The test asserts that the task returned by WaitAsync has already completed.
- Actual: Only a 30-second bound; no assertion.

## Re-audits

- 2026-12-28 | 2026-12-28_1510.md | reproduces: no | The pattern still matches lines 23 and 41, in other tests; the named test now asserts wait.IsCompletedSuccessfully.

## Log

- 2026-12-19: filed proposed.
- 2026-12-19: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
- 2026-12-28: accepted -> closed. Re-audit 2026-12-28_1510.md: the reproduction no longer reproduces.
