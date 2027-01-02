# Handover, 2027-01-02, wound down for the disk upgrade

Stewart (2027-01-02, relayed by the Chief of Staff): finish current work, start nothing new, then stay idle.
Check each line against GitHub before acting on it.

## Released

- `v1.0.5`, tagged at `73e08b4d09` (pull request 543): 43 files, marked latest, all 16 packages on nuget.org. It carries
  EXT-348 to EXT-353. Surly confirmed them on Windows and was re-pinning the book to it.

## State

- `work/dark-factory` holds work not yet on `master`: EXT-354 to EXT-360 (BL-7727 to BL-7733), and BL-7723 to BL-7726,
  BL-7734 to BL-7737. CI, Integration and both Unix runs passed at `92a559b568`. All these tasks are `Done`.
- Nothing is parked half-done. No lanes are running and `lane-1` is removed.
- Backlog: BL-7694, BL-7718, BL-7719, BL-7720, BL-7738, BL-7739.
- The audit is due. Start it with about 35 GB free.
- The branches `release/v1.0.4` and `release/v1.0.5` are merged and still there; deleting them needs approval.

## Do first on return

1. Messages and watcher, as CLAUDE.md says.
2. Review `origin/master...work/dark-factory`, ask the Surly Cookbook Author to approve the merge, merge, and tag
   `v1.0.6` under the standing patch rule (the EXT fixes). Then tell Surly; its regression showed EXT-354 to 360 failing
   on `v1.0.5`.
3. Then the backlog and the audit.

## Seen this time

- GitHub often gives no Mac runner: a job ends `cancelled` with nothing failed. Rerun it, or rely on a later run.
- The computer ran out of memory once, and Claude Code stopped the message watcher. Check it is running.
