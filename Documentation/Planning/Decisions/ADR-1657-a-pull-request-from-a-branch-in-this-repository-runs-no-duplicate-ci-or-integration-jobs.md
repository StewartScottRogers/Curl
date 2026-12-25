# ADR-1657: A pull request from a branch in this repository runs no duplicate CI or Integration jobs

- Status: Accepted
- Date: 2026-12-18
- Task: BL-6875
- Decided by Claude under Stewart's delegation.
- Widens ADR-0814 from the shift-end merge's pin to every pull request whose head branch is in
  this repository.

## Context

GitHub's hosted macOS runners were the slowest step of every release and merge on 2026-12-17 and
2026-12-18. Jobs waited an hour or more, or were cancelled with no runner ever assigned, and
v0.4.0-preview.25, .26 and .28 each needed competing runs cancelled and reruns. Three suspected
duplicates were measured (`gh run list --workflow CI`, `gh run view --json jobs`):

1. **`master` after a shift-end merge.** Runs 50211284016 and 50232190097 ran all four macOS jobs,
   and both `Tree already tested` jobs said why:
   `Neither the head commit nor a parent with tree f25c3fd7d2... has a passed CI push run`. The
   merge commit's tree really was new. `master` held a gap merge (#499, `Gap/Tools/` and
   `Gap/Findings/`) that `work/dark-factory` lacked, because master had not been merged back into
   `work/dark-factory` after that gap merge. That is not a CI duplicate. The merge rule already
   says to merge master back into `work/dark-factory` after an audit or gap merge, which leaves the
   next shift-end merge's tree equal to a tested one and lets `tested-tree` skip it.
2. **The gap branch's pull requests.** Each commit on `gap` with an open pull request ran CI twice,
   once for the push and once for the pull request, both in full on all three platforms. From
   2026-12-10 to 2026-12-17 the pull request runs used 186 macOS runner minutes (12 of 16 runs
   reached a macOS runner) on commits their push runs were testing. The push runs used 283.
   Every merge rule reads the push run: the shift-end merge (`Wait-MergeCiRun`), and the audit and
   gap merges, "CI passed on Windows, Linux and macOS for the pull request's head commit". The
   only check `master` requires is the audit guard job (ruleset "Audit guard required on master"),
   which skips these pull requests by its own `if`. `gh pr checks` is only reported
   (`/ship`, `/pr-review`, github-operator), never used to decide a merge.
3. **Cancelled `work/dark-factory` runs.** 123 runs were cancelled on 2026-12-17 and 2026-12-18.
   All 123 had no jobs at all: concurrency cancelled them while they waited, before any runner was
   assigned. They cost no runner time, so nothing changes.

## Decision

On a `pull_request` run whose head repository is this repository
(`github.event.pull_request.head.repo.full_name == github.repository`), `ci.yml`'s `guard-hooks`,
`audit-self-tests`, `test`, `mcp-pack`, `quality-shard` and `quality` jobs and `integration.yml`'s
`integration` job are skipped by their `if`. This replaces ADR-0814's
`!startsWith(github.head_ref, 'factory/merge-')`, a special case of the new rule. The shift-end
pin is a branch here, whose head commit `work/dark-factory`'s push run passed. A pull request from
a fork has no push run here, so it still runs every job. Push runs, `master`'s included, are
unchanged, as are `tested-tree`, the audit guard and every concurrency setting.

## Consequences

- A gap or audit pull request starts no build, test, pack or quality job; its commit is tested
  once, by its push run. That saves about 186 macOS runner minutes a week at the 2026-12 gap pace,
  plus the same jobs on Windows and Linux.
- A pull request's own checks show those jobs as skipped. Its head commit's push run holds the
  results, as it did for the shift-end pin.
- A pull request's merge commit (head merged into base) is no longer tested before the merge.
  It never was decisive: every merge rule reads the head commit's push run, and `master`'s push
  run tests the real merge commit straight after.
- Duplicate 1 is closed by the merge rule that already exists: after an audit or gap merge, merge
  master into `work/dark-factory` before the next shift-end merge.
