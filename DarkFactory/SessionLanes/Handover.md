# Handover, 2026-12-30, after the v1.0.1 tag

Check each line against GitHub before acting on it.

## Released

- `v1.0.1`: Stewart approved candidate `f43c53e791`; merged to `master` as `f0a37aee` (pull request 534), CI passed there
  (run 52698082882), tag pushed. `master` is merged back into `work/dark-factory`.
- To finish: release run 52698933744 (waiting on Mac machines). Then check the release (public, latest, 43 files) and nuget.org
  (16 packages), send Surly the tag and commit, and reply `done` to ohreallymedia's message about the new `messages.sh`.
- Restart the `preview` build, run 52698082910, cancelled for the Mac queue: `gh run rerun 52698082910`.

## Unfinished

- Lane 1 stopped on the monthly spend limit, fixing the review's second finding (BL-7638: on Windows, a failed upload write over
  TLS 1.2 with `--cert` can lose the server's early reply). 12 changed files are saved on `lane-work/lane-1`.
- Tasks in `Tasks/Doing` with code pushed close with `Close-PassedTasks.ps1 -Run <id>` after a green CI run.
- Backlog: BL-7628, BL-7629, BL-7640, BL-7641 and any other file in `Tasks/Backlog`.
- The first review's two cosmetic points, not filed: a write error says 17 bytes for 16 on a bare-LF CONNECT reply with a closed
  `-D -`; the traced record length of a reset TLS 1.2 ChaCha20-Poly1305 connection says 37, not 29.
- The board's chart (tasks completed per day) is pushed in `990fc7c0a0`; check that
  https://stewartscottrogers.github.io/Curl/board/completed.json answers.

## After that

1. The audit (due), then the gap analysis.
2. The macOS fast tests are still switched off (`SKIP_MACOS_TESTS`).
3. Ask Stewart before deleting branches, among them `release/v1.0.1-candidate`.
4. Update the factory page, https://www.ohreallymedia.com/factory/, before the shift ends.
