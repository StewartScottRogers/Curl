---
id: AF-1088
title: Surviving mutant in OpenAsync (SystemNamedPipeOpener.cs:22): ServerIsLocal(name) && !File.Exists -> ||
auditor: quality
severity: Medium
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: quality:Extended/Features/NamedPipe/Curl.Extension.NamedPipe.UnitLibrary/SystemNamedPipeOpener.cs:OpenAsync-and:surviving-mutant
reproduction: mutation Extended/Features/NamedPipe/Curl.Extension.NamedPipe.UnitLibrary/SystemNamedPipeOpener.cs:22:&&
task: BL-7567
tasks: BL-7567
found: 2026-12-28
found-at: cebcce45dba0a59ce9b1352300ba3ca5cf758279
scorecard: 2026-12-28_1510.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1088 - Surviving mutant in OpenAsync (SystemNamedPipeOpener.cs:22): ServerIsLocal(name) && !File.Exists -> ||

## Summary

Medium finding from the quality auditor at `Extended/Features/NamedPipe/Curl.Extension.NamedPipe.UnitLibrary/SystemNamedPipeOpener.cs:22`: Surviving mutant in OpenAsync (SystemNamedPipeOpener.cs:22): ServerIsLocal(name) && !File.Exists -> ||.

## Evidence

Location: `Extended/Features/NamedPipe/Curl.Extension.NamedPipe.UnitLibrary/SystemNamedPipeOpener.cs:22`

The filter decides whether a connect timeout is reported as 'The named pipe was not found'. With the mutant, a local pipe that exists but is busy is reported as missing. The == mutant in ServerIsLocal at line 36 survived for the same reason: the unit tests use only FakeNamedPipeOpener, the class is excluded from coverage as needing a live pipe, and there is no NamedPipe IntegrationTests project to run it.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Invoke-MutationTest.ps1 -Site Extended/Features/NamedPipe/Curl.Extension.NamedPipe.UnitLibrary/SystemNamedPipeOpener.cs:22:&& -Member OpenAsync -ExcludeBaselineFailures -TimeoutSeconds 600
```

- Expected: killed
- Actual: survived

## Re-audits

- 2026-12-30 | 2026-12-30_1323.md | not re-audited | Ran the -Site command: site-missing. OpenAsync in SystemNamedPipeOpener.cs no longer holds a `&&`. An extra run at line 43 (IsMissingLocalPipe) was killed, but that is a different site.

## Log

- 2026-12-28: filed proposed.
- 2026-12-28: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
