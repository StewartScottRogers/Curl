# Hand-over

Where the last session-lane shift stopped, for the next coordinator on any computer. Replace this text at the end of each shift.
Stopped on 2026-12-25 at about 04:50 Arizona time, because the usage credits ran out. No lane is running.
Read `Tasks/Doing` and each task's Notes beside it.

## First, in this order
1. **v0.4.0-preview.32** (Stewart approved the merge; tag at `f010a8253c`, pull request 522): release run 51757564253 had 19 of 27 jobs passed
   and 8 waiting for a macOS runner. If they ended as "not acquired by Runner", run `gh run rerun 51757564253 --failed`. When it is exactly
   `success`, check the GitHub release and the 16 packages on nuget.org, then send Surly and Surl the tag and commit with
   `Messages/messages.sh`: it holds the fixes for Surly's five faults (BL-7336 to BL-7340). Neither has been told yet.
2. **CI on `work/dark-factory`**: runs 51778643531 (`6d38c5123b`) and 51779334146 (`f4c952e243`) were waiting. The second covers BL-7357 and BL-7332.
   Close what a passed run covers. BL-7357 has one open box: read why first.
3. **BL-7350** passed CI (run 51769889836). Its first criterion is open: measure curl 8.24.0 in the containers `i81b4u/byo-curl:8.24.0-2026121601`
   and `curlimages/curl:8.24.0`, with and without a UTF-8 locale, then close it.
4. Merge `master` into `work/dark-factory` (it brings only the merge commit of pull request 522).

## Unfinished work, on `lane-work/lane-<n>`
The head of `Save-LaneWork.ps1` says how to take a branch up. Leave its `handoff/` folder out of `work/dark-factory`.
None of it counts as checked: run the full check, the gates and the comparison with curl again before a push.

| Lane | Saved | Holds | Next |
|---|---|---|---|
| 1 | `39a4795ff4` | BL-7220, two commits with notes and criteria | Rebase, retest, push; then BL-7354, 7355 |
| 2 | `56c4037cba` | BL-7312: a change in `PoolingConnector.cs` and its test | Finish, test; then BL-7350 above |
| 3 | `2bd43c4428` | BL-7363 (High): one commit and later edits that close a race and the echo during the Expect wait | Full check, push; then BL-7323 |
| 4 | nothing | BL-7332 is pushed (`f4c952e243`); BL-7395 is claimed, not started | BL-7395 |
| 5 | `e3aa57a6ff` | BL-7139, three commits; it was renumbering a follow-up from BL-7386 to BL-7396 | Check the numbers, retest, push |
| 6 | `8ae574a789` | BL-7353: in progress, tests written | Finish, Windows and Linux tests; then BL-7346 |
| 7 | `71dd7ef6d1` | BL-7359, with ADR-1954: in progress | Finish, compare with curl; then BL-7358, 7385, 7245 |

## To know
- For the next preview, already on `work/dark-factory` and not in preview.32: BL-7362 (HTTP/2 uploads that hung), BL-7352 (a crash on a damaged
  `.p12` file) and BL-7219 (mail lost under `--speed-time` on Linux). BL-7363 should join them.
- macOS tests are off (`SKIP_MACOS_TESTS`), so nothing since `54289fa69d` was tested there.
- Upstream case 1792 failed once in CI on time and was never reproduced (BL-7368). Its failure now prints the measured seconds.
- Write a task's criteria before claiming it, and check that its number is free: lanes used the same numbers several times this shift.
- A push whose newest commit says `[skip ci]` gets no CI run, even when it carries code.
- The next free ADR number is 1957. 1946, 1947, 1951 to 1953, 1955 and 1956 were handed to lanes: check before using them.
- With Stewart: going through the old stashes and local branches. Delete none without asking.
