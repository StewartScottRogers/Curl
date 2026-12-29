---
id: AF-1019
title: CI run 47002744427 (a4cde867) was not filed, covered or green within 30 minutes; red for 126.85 minutes
auditor: process
severity: Low
status: closed
reason: Stewart closed it on 2026-12-29: it records one past event, which no change can repair, so every re-audit would find it again. Not evidence that the cause is fixed; new cases are still reported.
key: process:logs:run-47002744427:ci-red
reproduction: none
task: BL-6924
tasks: BL-6369, BL-6924
found: 2026-12-04
found-at: f039550068ef06ade31c27347dd15b363f7bbddd
scorecard: 2026-12-04_1412.md
duplicate-of:
closed: 2026-12-29
closed-how: stewart
closed-by: stewart
---
# AF-1019 - CI run 47002744427 (a4cde867) was not filed, covered or green within 30 minutes; red for 126.85 minutes

## Summary

Low finding from the process auditor at `logs/ci-runs.json`: CI run 47002744427 (a4cde867) was not filed, covered or green within 30 minutes; red for 126.85 minutes. Reported by an auditor flagged unreliable in 2026-12-04_1412.md.

## Evidence

Location: `logs/ci-runs.json`

The run failed, ending 2026-12-03T00:39:24Z. No coordinator log names it (the last coordinator log stops 12-02 16:29 local, 23:29Z), and no task or commit names it. The first CI-fix filing after it is a126abc35c at 01:33:25Z (BL-6268 to BL-6271, from run 47009954043), 54 minutes later. Later failed runs in the spell: 47005052705, 47006470709, 47009954043 and 47011388318. Green again 02:46:15Z. The failing test of run 47002744427 was not established.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Measure-FactoryProcess.ps1 -Since 2026-11-25 -LogRoot Z:\repos\Curl.audit\20261204-141225\logs -CiRunsJson Z:\repos\Curl.audit\20261204-141225\logs\ci-runs.json; Select-String -Path Z:\repos\Curl.audit\20261204-141225\logs\DarkFactory-*.log -Pattern 47002744427; git log f039550068 --grep=47002744427 --oneline
```

- Expected: Each failed run is filed, covered by a live task or followed by a green run within 30 minutes of ending.
- Actual: Spell from 2026-12-03T00:39:24Z, 126.85 min, runId 47002744427; no log line or commit names the run; first filing 54 minutes after it ended.

## Re-audits

- 2026-12-19 | 2026-12-19_0307.md | reproduces: yes | In this window, run 50418392123 was not filed, covered or green within 30 minutes (green after 152.7).
- 2026-12-28 | 2026-12-28_1510.md | reproduces: yes | Ran the reproduction: no log hit or commit for 47002744427. In this window run 51224074808 was first fixed 45.8 minutes after it ended, and 51450642650 has no record at all.

## Log

- 2026-12-04: filed proposed.
- 2026-12-29: accepted -> closed. Stewart closed it on 2026-12-29: it records one past event, which no change can repair, so every re-audit would find it again. Not evidence that the cause is fixed; new cases are still reported.
