---
id: BL-6749
title: Move the gap office's target to curl 8.24.0 and file the tasks of the 8.24.0 findings
priority: High
assignee: Claude
pipeline: direct
depends-on: [BL-6741, BL-6742, BL-6743, BL-6744, BL-6745, BL-6746, BL-6747, BL-6748]
touches: [Gap/Baselines/target.json, Gap/Findings, Gap/README.md, Gap/Tools/Measure-UpstreamCases.cs]
lane: no
requirement: none
created: 2026-12-16
completed: 2026-12-17
---
# BL-6749 — Move the gap office's target to curl 8.24.0 and file the tasks of the 8.24.0 findings


## Goal

The gap office targets curl 8.24.0. A gap run has measured Windows, Linux and macOS against it, and
every open 8.24.0 finding has a task.

## Context

ADR-1641 step 3, done in an interactive session only, because it writes `Gap/` on the `gap` branch. It
repeats BL-6194; read its Notes first (`Tasks/Done/2026-12-03/`).

The release watch recorded 8.24.0 on `gap` on 2026-12-15 (`8adfd3050c`): `curl-8.24.0.json`,
`newest.json`, `Gap/Upstream/8.24.0/`, and three `scope: newest` findings.

- GF-0136: the behaviour cases.
- GF-0137: `--dump-header`, `--show-headers` and `--time-cond` (BL-6746).
- GF-0138: `mqtts` "added". Only upstream's protocol document is new here. Curl has served `mqtts`
  since before this release, so it should measure as a match.

Steps:

1. Set `Gap/Baselines/target.json` to `{ "version": "8.24.0", "decidedBy": "ADR-1641" }`. Name the new
   target in `Gap/README.md` and `Gap/Tools/Measure-UpstreamCases.cs`.
2. Turn those findings into `scope: target`, and drop the 54 removed cases from GF-0136.
3. Run `Gap\RunGapAnalysis.cmd -NewTab` on Windows. The reference must be an 8.24.0 Schannel build:
   Git for Windows once a stable release has it, or a PortableGit of `v2.98.0-rc2.windows.1` through
   `CURL_GAP_REFERENCE_CURL`.
4. File the `Close GF-####` tasks with `Gap/Tools/New-TasksFromGaps.ps1`.
5. Open the `gap` pull request, and merge it once CI is green, under the standing exception.

## Acceptance criteria

- [x] `Gap/Baselines/target.json` on `gap` says `8.24.0` and names ADR-1641.
- [x] A gap scorecard dated after this task's claim names target 8.24.0 and has a column for each of windows, linux and macos.
- [x] Every open `scope: target` finding of that run has a `Close GF-####` task, named in Notes.

## Notes

- Target moved on `gap` in `9315d7f524`; GF-0136 to GF-0138 set to `scope: target`, 54 removed cases dropped from GF-0136.
- Run 2026-12-16_1923 measured `92cff7a031`. Windows reference: PortableGit 2.98.0-rc2 ucrt64 curl 8.24.0 (Schannel) through `CURL_GAP_REFERENCE_CURL`.
- The first Linux/macOS measurement was dispatched from `master` (still 8.23.0) and disagreed on the target; it was moved to the run's `stale-target-8.23.0\` and re-measured from `gap` (gap-platforms run 49976025154). Scorecard `044bdcb228`: windows 99.0%, linux 98.9%, macos 98.9%. Dispatch gap-platforms with `--ref gap` when the target changes before the gap PR merges.
- PR #498 merged into `master` (`6614f0019b`) with CI green on all three platforms; `master` merged into `work/dark-factory` (`461ef9a01f`).
- Close tasks: BL-6254 (GF-0101), BL-6834 (GF-0102), BL-6835 (GF-0115), BL-6836 (GF-0134), BL-6837 (GF-0136), BL-6828 (GF-0078), BL-6838 to BL-6850 (GF-0139 to GF-0151), BL-6851 (GF-0152), BL-6852 (GF-0153), BL-6856 (GF-0156). BL-6853 and BL-6854 (GF-0154, GF-0155) and BL-6829 to BL-6833 (GF-0082, 0083, 0085, 0095, 0097) were deferred: their findings closed on the 8.24.0 re-measure.
- GF-0134 was the gap probes leaving Curl's extensions on; `Invoke-GapRun` now sets `CURL_EXTENSIONS=0` (`8c2c67db0c`).

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 722783cc 4515c10f 2d97178a.
- 2026-12-17: Doing -> Done. Gap office targets 8.24.0; 3-platform scorecard 044bdcb228; PR #498 merged (6614f0019b); every open target finding has a Close task.
