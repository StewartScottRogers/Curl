# Handover, 2026-12-29, 19:10 Arizona time

Stewart changed the Claude account in the middle of a shift. This page is the state at that moment. Check each line against
GitHub before acting on it.

## Released

- `v1.0.0` is public: tag on `819c82597f`, 43 files, 16 packages on nuget.org. Surly was told, with its two known faults (BL-7611,
  BL-7612). Both are fixed on `work/dark-factory`.
- `master` is `8e7ff9b72a` (pull request 533, 15 audit findings closed by Stewart). It is already merged into `work/dark-factory`.

## Next: `v1.0.1`

**Stewart has not approved this merge or this tag yet.** Ask him for both in one question, with the exact commit.

1. The commit must contain BL-7623 (lane 4: `git log origin/work/dark-factory --grep BL-7623`). It was being pushed at 19:06.
2. CI on that commit must be `success`. Wait with `Wait-CiRun.ps1`, close tasks with `Close-PassedTasks.ps1 -Run <id>`.
3. Review before the merge: two reviews are done and nothing blocks. A third, of `2e1a86df2d` (BL-7603), `b5e7c30b48` (BL-7604) and
   `0844e82860` (BL-7625), was running. If its result is lost, repeat it. Code pushed later than these needs a review too.
4. After his yes: a branch at that commit, a pull request to `master`, merge with `--match-head-commit`, CI on `master`, then tag
   `v1.0.1`. If a Mac job finds no machine, use `gh run rerun <id> --failed`, never "Re-run all jobs".
5. Then check the release (public, latest, 43 files) and nuget.org (16 packages), and send Surly the tag and commit. It may be
   waiting for `v1.0.1` before it verifies its book.
6. Reply `done` to ohreallymedia's message about the new `messages.sh` once that file is on `master`.

## Lanes

Each lane's work is saved on GitHub by `Save-LaneWork.ps1`. The tasks are in `Tasks/Doing`.

| Lane | Task | State at 19:05 |
|---|---|---|
| 1 | BL-7622, login after a proxy's 407 and a failed reconnect | written; full local checks running, then a GitHub check |
| 2 | BL-7609, proxy Digest count | written, being tested; rebase on BL-7622 before the push |
| 3 | BL-7603, HTTP/3 with broken tunnels | pushed and settled; closes with the next green CI run |
| 4 | BL-7623, then BL-7606 | BL-7623 being pushed; BL-7606 half done in local commit `ffc5636f0e` |
| 5 | BL-7621, error text of a failed `-D -` on Linux | local commit `95762c7511`; tunnel case waits for BL-7623 |
| 6 | BL-7607 and BL-7618, Windows TLS | written; local checks done or running, then a GitHub check |
| 7 | BL-7626, bare CR in a CONNECT header line | started; stays out of `ConnectReplyHeadOutput.cs` |

The backlog is empty and nothing is blocked. Rules given to the lanes: read the whole diff as a hostile reviewer before a push, check
the other callers, and name cosmetic leftovers in Notes instead of filing them. Next free ADR: 2044.

## After the lanes

1. The audit (it was due: about 24 accepted findings wait for a re-audit), then the gap analysis, which needs Mac machines at GitHub.
2. The macOS fast tests have not run since before 2026-12-22 (`SKIP_MACOS_TESTS`).
3. Clean up: worktrees `review-20261228` and `review-20261229` beside the lanes, and the session's scratch folder. Branches
   `factory/merge-2026122*`, `factory/preview-33-header-fix`, `factory/macos-tests-20261229` and `lane-check/release-fix` need
   Stewart's yes before they are deleted.
4. Update the factory page, https://www.ohreallymedia.com/factory/, before the shift ends.
5. Offer without an answer yet: `RunClaude.cmd` still starts Opus; `hrdrClaudeNative.cmd` starts the newest Sonnet.
