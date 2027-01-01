# Handover, 2027-01-01, factory closed by Stewart

Check each line against GitHub before acting on it.

## Released

- `v1.0.3`: tagged at `17e3efc8d8` (pull request 541), CI passed there. It carries the security fix EXT-345, the MASQUE
  cancelled-read fix and the other work of pull requests 540 and 541. **Not confirmed out:** the `Release` run 53166420510
  was still queued for GitHub's runners at the close. Check it, the 16 packages on nuget.org, then tell Surly.
- The `preview` build and `dark-factory-unix` run of `master` at `7b87e425b9` were cancelled to free Mac runners. A push to
  `master` makes `preview` again.

## State

- `work/dark-factory` holds work not yet on `master`: BL-7699 to BL-7708, BL-7712, BL-7713 (EXT-346, EXT-347; EXT-343 is
  BL-7703), and the rule changes of 2027-01-01 (chain of command, Defender alerts, compatibility standard, message tree).
  The combined tree built with no warnings; its fast tests were run lane by lane, not together. CI has not passed on it.
- Those tasks are in `Doing`, each with a note. Close them when a green run covers them.
- No lanes running. Worktrees `<clone>.lanes/lane-1` to `lane-3` are clean and their commits are on the branch; remove them.
- The audit is due. It needs about 15 GB of disk and was stopped twice for space; start it with about 35 GB free.

## Next

1. Confirm the `v1.0.3` release.
2. Wait for CI on `work/dark-factory`, merge it (routine: the Surly Cookbook Author), and tag the next patch.
3. Surly's `coap` findings EXT-348 to 351: BL-7714 to BL-7717, the first three High. Then BL-7709, BL-7710, BL-7718, BL-7719.
4. Mark the claimed broadcast messages handled if `messages.sh check` still lists them.
