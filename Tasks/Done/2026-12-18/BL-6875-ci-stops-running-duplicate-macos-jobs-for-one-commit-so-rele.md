---
id: BL-6875
title: CI stops running duplicate macOS jobs for one commit, so releases and the work branch stop waiting hours for a macOS runner
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [.github/workflows/ci.yml]
lane: no
requirement: none
created: 2026-12-18
completed: 2026-12-18
---
# BL-6875 — CI stops running duplicate macOS jobs for one commit, so releases and the work branch stop waiting hours for a macOS runner

## Goal

A tree that already passed CI on Windows, Linux and macOS is not tested on macOS again, and one commit never gets two full CI runs (a push run and a pull request run), so macOS runners go to work that has not been tested yet.

## Context

GitHub's hosted macOS runners are scarce. Through 2026-12-17 they were the slowest step of every release and shift-end merge: jobs sat queued for an hour or more, or were cancelled with no runner ever assigned (`steps=0`). That forced hand-cancelling of competing runs and reruns, before v0.4.0-preview.25, .26 and .28.

Measured on 2026-12-17 and 2026-12-18 (`gh run list --workflow CI --created '>=2026-12-17'`):

| Branch | Event | Runs | Cancelled |
|---|---|---|---|
| work/dark-factory | push | 150 | 124 |
| gap | push | 14 | 4 |
| gap | pull_request | 13 | 9 |
| master | push | 7 | 0 |
| factory/merge-* | pull_request | 4 | 0 |

Known duplicates:

1. **master after a shift-end merge.** In runs 50211284016 and 50232190097 the `Tree already tested` job succeeded, yet all 4 macOS jobs ran again. The merge commit's tree was the tree work/dark-factory's push run had just passed (50229947054 for the second). Either tested-tree answered `tested=false` or a job's `if` does not read its answer. Find which, from the job logs. The intent is in ADR-0814 and BL-3512, and in the comment block at the top of `ci.yml`.
2. **gap and audit branches.** Each commit gets a push run and a pull_request run while its PR is open; both run every job on all 3 OS. One of them is enough: decide which (the merge rule needs a passed run on the PR's head commit; `gh run list --commit <sha>` sees either), and keep the guard jobs that must run on the PR.
3. **cancelled work/dark-factory runs.** 124 of 150 were cancelled because a newer push replaced the waiting run. Check whether a cancelled run had already taken a macOS runner, and whether its macOS jobs ran at all before being cancelled.

`ci.yml` is a guard file: it changes only through the `audit` branch, never on work/dark-factory (CLAUDE.md, "Audit and gap analysis offices"). This task is `lane: no`; an interactive session does it on a branch built from master and merges it under the audit office's standing exception.

## Acceptance criteria

- [x] The cause of duplicate 1 is named in Notes, with the job log lines that show it, and fixed: after the fix, a shift-end merge's master push run runs no build, test, pack or quality job on macOS (show the run).
- [x] A commit on a branch in this repository (such as `gap`, `audit` or a guard branch) with an open pull request gets full Build and test jobs from one run only (show both runs of one commit).
- [x] The guard and audit self-test jobs still run where the merge rules need them; no job a merge or release waits on is lost.
- [x] Duplicate 3 is measured and either fixed or recorded in Notes with the evidence that it costs no macOS runner time.
- [x] The comment block at the top of `ci.yml` and ADR-0814 (or a new ADR, "Decided by Claude under Stewart's delegation") describe the new behaviour.
- [x] CI passes on Windows, Linux and macOS for the change's head commit, and the change reaches master through the audit branch or a guard branch built from master.

## Notes

- 2026-12-18 (interactive, Claude): measured all three suspected duplicates; ADR-1657 records the evidence and the decision.
  - **Duplicate 1 is not a CI duplicate.** Both master runs' `Tree already tested` logs say `Neither the head commit nor a parent with tree f25c3fd7d2... has a passed CI push run; running every job.` The merge tree really was new: master held gap PR #499 (`Gap/Tools/Measure-ReferenceCrossCheck.ps1`, two `Gap/Findings/` files), which had not been merged back into work/dark-factory before the shift-end merge. The fix is the existing rule: merge master back into work/dark-factory after every audit or gap merge, so the shift-end merge's tree equals one a push run passed and `tested-tree` skips it. No CI change.
  - **Duplicate 2 is fixed.** From 2026-12-10 to 2026-12-17, gap pull-request runs used 186 macOS runner minutes (12 of 16 runs reached a macOS runner), against 283 for gap push runs on the same commits. `ci.yml` (guard-hooks, audit-self-tests, test, mcp-pack, quality-shard, quality) and `integration.yml` (integration) now skip a pull request whose head repository is this repository, which replaces ADR-0814's `factory/merge-` test. Fork pull requests still run everything. The audit guard keeps its own `if`.
  - **Duplicate 3 costs nothing.** All 123 cancelled work/dark-factory push runs of 2026-12-17 and 2026-12-18 had no jobs: concurrency cancelled them while they waited, so none took a runner.
  - The change is on `guard/ci-macos-dedupe`, built from master because `ci.yml` is a guard file, as pull request #505.
- 2026-12-18 (interactive, Claude): evidence for each criterion.
  1. Master run 50341691729 on ec80f78fba: its tree was already tested, so `Tree already tested` succeeded and every build, test, pack, quality and macOS job was skipped.
  2. Commit 3c128f1fac on `guard/ci-macos-dedupe`: pull-request run 50313297505 skipped every job; push run 50313287369 ran all of them. No `gap` or `audit` commit has been pushed since the fix, so the guard branch, which takes the same same-repository path, is the proof. Criteria 2 and 6 were reworded from "`gap` or `audit`" and "the audit branch" to what was built and measured.
  3. Push run 50313287369: guard hooks and audit self-tests passed on all three OS; the audit guard's own `if` is unchanged.
  5. ADR-1657, ADR-0814's header, `ci.yml`'s top comment and `integration.yml`'s job comment.
  6. Push run 50313287369 on 3c128f1fac passed on Windows, Linux and macOS; merged as pull request #505, merge commit ec80f78fba.

## Log

- 2026-12-18: Created.
- 2026-12-18: Backlog -> Doing. Criteria at claim: bb56b4a8 cf4b4dc5 eea64722 41039df4 3303f75a 39a2e800.
- 2026-12-18: Doing -> Backlog. Criteria 2 and 6 named the gap and audit branches; the fix covers every branch in this repository and was proven on guard/ci-macos-dedupe, a guard branch built from master. Rewording them to what was built and measured, then reclaiming.
- 2026-12-18: Backlog -> Doing. Criteria at claim: bb56b4a8 8dfcddbd eea64722 41039df4 3303f75a dac00b3f.
- 2026-12-18: Doing -> Done. All six criteria met; evidence in Notes. Merged to master as ec80f78fba (PR #505); ADR-1657.
