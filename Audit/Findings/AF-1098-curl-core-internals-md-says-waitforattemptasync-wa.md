---
id: AF-1098
title: Curl.Core Internals.md says WaitForAttemptAsync waits no longer than 2 s past -m; it waits 3 s
auditor: truthfulness
severity: Low
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: truthfulness:Transfer/Core/Curl.Core.UnitLibrary/Internals.md:WaitForAttemptAsync-limit:false-statement
reproduction: none
task: BL-7571
tasks: BL-7571
found: 2026-12-28
found-at: cebcce45dba0a59ce9b1352300ba3ca5cf758279
scorecard: 2026-12-28_1510.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1098 - Curl.Core Internals.md says WaitForAttemptAsync waits no longer than 2 s past -m; it waits 3 s

## Summary

Low finding from the truthfulness auditor at `Transfer/Core/Curl.Core.UnitLibrary/Internals.md:18`: Curl.Core Internals.md says WaitForAttemptAsync waits no longer than 2 s past -m; it waits 3 s. Reported by an auditor flagged unreliable in 2026-12-28_1510.md.

## Evidence

Location: `Transfer/Core/Curl.Core.UnitLibrary/Internals.md:18`

Internals.md says '`MaxTimeWatchdog.WaitForAttemptAsync` waits for an attempt no longer than 2 s past `-m`'. WaitForAttemptAsync waits EndingLimit, which MaxTimeWatchdog.cs:155 sets to TimeSpan.FromSeconds(3).

## Reproduction

Run from the repository root:

```powershell
Select-String -Path 'Transfer/Core/Curl.Core.UnitLibrary/Internals.md' -Pattern 'no longer than 2 s'; Select-String -Path 'Transfer/Core/Curl.Core.UnitLibrary/MaxTimeWatchdog.cs' -Pattern 'EndingLimit \{'
```

- Expected: The document states the constant's value, 3 s
- Actual: The document says 2 s; the constant is TimeSpan.FromSeconds(3)

## Re-audits

- 2026-12-30 | 2026-12-30_1323.md | reproduces: no | Internals.md:18 now says 3 s, the same as MaxTimeWatchdog.cs:155.

## Log

- 2026-12-28: filed proposed.
- 2026-12-28: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
