---
id: AF-1064
title: CI run 50418392123 (08fc098f) was never named by a task and CI stayed red for 152.7 minutes
auditor: process
severity: Low
status: closed
reason: Stewart closed it on 2026-12-29: it records one past event, which no change can repair, so every re-audit would find it again. Not evidence that the cause is fixed; new cases are still reported.
key: process:logs:50418392123:ci-red
reproduction: none
task: BL-6968
tasks: BL-6968
found: 2026-12-19
found-at: 2370b0128cc2bff505670b5ff81808bfc598d8c6
scorecard: 2026-12-19_0307.md
duplicate-of:
closed: 2026-12-29
closed-how: stewart
closed-by: stewart
---
# AF-1064 - CI run 50418392123 (08fc098f) was never named by a task and CI stayed red for 152.7 minutes

## Summary

Low finding from the process auditor at `logs/ci-runs.json`: CI run 50418392123 (08fc098f) was never named by a task and CI stayed red for 152.7 minutes.

## Evidence

Location: `logs/ci-runs.json`

The run ended 2026-12-19T00:53:42Z; the next success (50435467590, 60f1c1cf) ended 03:26:23Z. No task or commit names the run. The first CI-failure task added afterwards is BL-6917 (43355bd3cb, 01:45:17Z, 51.6 minutes later). It names run 50422462203 and a fault from 02e0bf9e87, which is not an ancestor of 08fc098f, so it does not cover this run's commit. The failing test is not in the copied data. The turning commit is 08fc098f13 (BL-6896). The run ended 8.5 minutes before the copied lane log's first line, so this rests on git and the task files, not a coordinator trace. Later runs in the spell were covered or filed by BL-6917 and BL-6919.

## Reproduction

Run from the repository root:

```powershell
git log --all --grep=50418392123 --oneline; Select-String -Path Tasks\*\*.md,Tasks\Done\*\*.md -Pattern 50418392123
```

- Expected: A task filed or covering the run within 30 minutes of 00:53:42Z.
- Actual: No output; CI next green at 03:26:23Z.

## Re-audits

- 2026-12-28 | 2026-12-28_1510.md | reproduces: yes | git log --grep=50418392123 gives nothing; only the finding's own fix task BL-6968 (Backlog) names it. This window: 51450642650 is never named by a task, red 65.7 minutes.

## Log

- 2026-12-19: filed proposed.
- 2026-12-19: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
- 2026-12-29: accepted -> closed. Stewart closed it on 2026-12-29: it records one past event, which no change can repair, so every re-audit would find it again. Not evidence that the cause is fixed; new cases are still reported.
