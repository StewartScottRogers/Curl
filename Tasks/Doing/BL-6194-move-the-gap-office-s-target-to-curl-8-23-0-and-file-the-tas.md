---
id: BL-6194
title: Move the gap office's target to curl 8.23.0 and file the tasks of the 8.23.0 findings
priority: High
assignee: Claude
pipeline: direct
depends-on: [BL-6188, BL-6189, BL-6190, BL-6191, BL-6192, BL-6193]
touches: [Gap/Baselines/target.json, Gap/Findings]
lane: no
requirement: none
created: 2026-12-02
completed:
---
# BL-6194 — Move the gap office's target to curl 8.23.0 and file the tasks of the 8.23.0 findings

## Goal

The gap office targets curl 8.23.0. A gap run has measured Windows, Linux and macOS against it, and
every open 8.23.0 finding has a task.

## Context

ADR-1528 step 3.4, done in an interactive session only, because it writes `Gap/` on the `gap`
branch. It repeats ADR-0479's BL-2128.

On 2026-12-02 the fixed release watch, run 46922704068, recorded 8.23.0 on `gap` (`e5115660a4`):

- `Gap/Baselines/newest.json` and `curl-8.23.0.json`
- `Gap/Upstream/8.23.0/`
- GF-0101 (`scope: newest`), for the removed `smb` and `smbs` protocols

The behaviour diff (67 added, 1 removed, 418 changed) got no finding of its own.
`Write-GapFindings.ps1 -ReleaseDiff` appended its items, 459 lines, to GF-0038 ("Upstream curl
8.22.0 changed behaviour items"), which is closed. Behaviour items are keyed
`behaviour:test<n>` in every release, so the 8.23.0 items matched the 8.22.0 finding. Fix that in
`Write-GapFindings.ps1`: a release diff's items belong to a finding for that release. Then take
the 8.23.0 items out of GF-0038 again, and file them as their own 8.23.0 finding.

Steps:

1. Set `Gap/Baselines/target.json` to `{ "version": "8.23.0", "decidedBy": "ADR-1528" }`.
2. Turn the 8.23.0 `scope: newest` findings into `scope: target` findings.
3. Run `Gap\RunGapAnalysis.cmd -NewTab`, which also triggers `gap-platforms.yml` for Linux and
   macOS, built from the 8.23.0 tarball.
4. File the `Close GF-####` tasks with `Gap/Tools/New-TasksFromGaps.ps1`.
5. Open the `gap` pull request, and merge it once CI is green, under the standing exception.

## Acceptance criteria

- [ ] `Gap/Baselines/target.json` on `gap` says `8.23.0` and names ADR-1528.
- [ ] GF-0038 holds only its 8.22.0 items, the 8.23.0 behaviour diff is its own finding, and `Write-GapFindings.ps1`'s self-test pins that a release diff never adds items to another release's finding.
- [ ] A gap scorecard dated after this task's claim names target 8.23.0 and has a column for each of windows, linux and macos.
- [ ] Every open `scope: target` finding of that run has a `Close GF-####` task in the board, named in this task's Notes.

## Notes

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: 299ca5df e08ff562 b1252851 760bce20.
- 2026-12-02: Doing -> Backlog. Parked for the shift restart (2026-12-02): an interactive task in Doing that no lane holds stops a shift from starting. Done so far on gap: target.json 8.23.0, GF-0101/GF-0102 scope target, Write-GapFindings rule 8 fix, watch starts CI (PR #454). Next: merge PR #454, reclaim, run the gap analysis.
- 2026-12-02: Backlog -> Doing. Criteria at claim: 299ca5df e08ff562 b1252851 760bce20.
