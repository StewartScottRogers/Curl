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
completed: 2026-12-02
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

- [x] `Gap/Baselines/target.json` on `gap` says `8.23.0` and names ADR-1528.
- [x] GF-0038 holds only its 8.22.0 items, the 8.23.0 behaviour diff is its own finding, and `Write-GapFindings.ps1`'s self-test pins that a release diff never adds items to another release's finding.
- [x] A gap scorecard dated after this task's claim names target 8.23.0 and has a column for each of windows, linux and macos.
- [x] Every open `scope: target` finding of that run has a `Close GF-####` task in the board, named in this task's Notes.

## Notes

- **target.json:** set to `{ "version": "8.23.0", "decidedBy": "ADR-1528" }` in `f15684f586` on `gap`.
- **GF-0038 and GF-0102:** GF-0038 was restored to its 8.22.0 items. The 8.23.0 behaviour diff (67 added, 418 changed) is GF-0102.
- **Write-GapFindings.ps1:** `a97e5120d8` changes rule 8 so a release diff never appends to a finding whose scope is not `newest`, with a self-test that passes under pwsh and PowerShell 5.1. The same commit makes the release watch start CI on `gap`. `8b84f07d79` fixes the watch's inventory, which had failed every week since 2026-10-26.
- **Reference curl:** the run used Git for Windows 2.56.1.2's curl 8.23.0, unpacked as a PortableGit through `CURL_GAP_REFERENCE_CURL`. The machine's own Git upgrade (ADR-1528 step 3.4) is still outstanding.
- **Gap run:** `2026-12-02_1655`, against `origin/work/dark-factory` at `3795412497`. Its scorecard `Gap/Scorecards/2026-12-02_1655.md` names target 8.23.0 and has windows, linux and macos columns.
- **Scores:** windows 93.3%, linux 93.3%, macos 93.4%, against 100% on 8.22.0. The drop is the 8.23.0 behaviour diff that ADR-1528 expected.
- **Merges:** PR #455 merged into `master` at `b16c88a45b`, after CI passed on all three platforms. A Windows rerun was needed for flaky HTTP/2 timeouts in test2402, test2404 and test2407. `master` was then merged into `work/dark-factory` at `bc07e5795a`.
- **Open target findings and their Close tasks:**
  - GF-0012 BL-6252
  - GF-0031 BL-6253
  - GF-0101 BL-6254
  - GF-0102 BL-6255
  - GF-0103 BL-6256
  - GF-0104 BL-6257
  - GF-0105 BL-6258
  - GF-0106 BL-6259
  - GF-0107 BL-6260
  - GF-0108 BL-6261
  - GF-0109 BL-6262
  - GF-0110 BL-6263
  - GF-0111 BL-6264
  - GF-0112 BL-6265
  - GF-0113 BL-6266
  - GF-0114 BL-6267
- **Linux and macOS:** they have no findings of their own, because every gap there is held by the release-diff findings GF-0101 and GF-0102.

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: 299ca5df e08ff562 b1252851 760bce20.
- 2026-12-02: Doing -> Backlog. Parked for the shift restart (2026-12-02): an interactive task in Doing that no lane holds stops a shift from starting. Done so far on gap: target.json 8.23.0, GF-0101/GF-0102 scope target, Write-GapFindings rule 8 fix, watch starts CI (PR #454). Next: merge PR #454, reclaim, run the gap analysis.
- 2026-12-02: Backlog -> Doing. Criteria at claim: 299ca5df e08ff562 b1252851 760bce20.
- 2026-12-02: Doing -> Done. Gap target is 8.23.0; scorecard 2026-12-02_1655 on three platforms; Close tasks BL-6252..BL-6267 filed; PR #455 merged.
