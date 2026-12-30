---
id: AF-1097
title: ADR-1807 says MaxTimeWatchdog gives a cancelled attempt 2 s to end; the code gives 3 s
auditor: truthfulness
severity: Low
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: truthfulness:Documentation/Planning/Decisions/ADR-1807-m-ends-a-transfer-whatever-it-is-stuck-in.md:EndingLimit:stale-adr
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
# AF-1097 - ADR-1807 says MaxTimeWatchdog gives a cancelled attempt 2 s to end; the code gives 3 s

## Summary

Low finding from the truthfulness auditor at `Documentation/Planning/Decisions/ADR-1807-m-ends-a-transfer-whatever-it-is-stuck-in.md:27`: ADR-1807 says MaxTimeWatchdog gives a cancelled attempt 2 s to end; the code gives 3 s. Reported by an auditor flagged unreliable in 2026-12-28_1510.md.

## Evidence

Location: `Documentation/Planning/Decisions/ADR-1807-m-ends-a-transfer-whatever-it-is-stuck-in.md:27`

Decision 4 says '`MaxTimeWatchdog` gives an attempt 2 s to end once `-m` has cancelled it', and the Consequences say 'point 4 at most its 2 s'. MaxTimeWatchdog.cs:155 has 'EndingLimit { get; } = TimeSpan.FromSeconds(3)'. ADR-2019 already cites 'its 3 s on the system's clock (ADR-1807)'. ADR-1807 has no amendment for the change, and its Decisions README row repeats 2 s.

## Reproduction

Run from the repository root:

```powershell
Select-String -Path 'Documentation/Planning/Decisions/ADR-1807-*.md' -Pattern '\b2 s\b'; Select-String -Path 'Transfer/Core/Curl.Core.UnitLibrary/MaxTimeWatchdog.cs' -Pattern 'EndingLimit \{'
```

- Expected: The same number of seconds in both
- Actual: 2 s in the ADR; TimeSpan.FromSeconds(3) in the code

## Re-audits

- 2026-12-30 | 2026-12-30_1323.md | reproduces: no | ADR-1807 now says 3 s, through its BL-7496 amendment (point 4). MaxTimeWatchdog.cs:155 uses TimeSpan.FromSeconds(3).

## Log

- 2026-12-28: filed proposed.
- 2026-12-28: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
