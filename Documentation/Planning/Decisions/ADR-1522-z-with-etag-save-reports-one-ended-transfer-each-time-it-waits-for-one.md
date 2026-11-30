# ADR-1522: `-Z` with `--etag-save` reports one ended transfer each time it waits for one

- Status: Accepted
- Date: 2026-11-29
- Task: BL-6176
- Decided by Claude under Stewart's delegation

## Context

ADR-1518 holds a transfer just added until the next one is set up, but each transfer still reported
as soon as it ended. Above `--parallel-max 1`, transfers already running could end while the next was
set up and report ahead of its `--etag-save` warning.

curl 8.22.0, measured 2026-11-29 (Windows, Schannel build), nothing listening on port 1, `N` URLs
before `--next --etag-save nodir/x`, eight runs of each of `--parallel-max` 2 and 3 with `N` 3, 4, 6
and 8, wrote the same order every time: `N - M` failure lines, the warning, then `M` failure lines,
where `M` is `--parallel-max`. Its loop handles one ended transfer, adds the transfer already set
up and sets up the one after before it handles another.

## Decision

- A transfer held before it is performed (ADR-1518) also reports only in its turn
  (`ParallelTransferQueue.WaitForReportTurnAsync`).
- `ParallelTransferQueue` gives a turn only while it waits for a transfer to end, for a free slot or
  at the end of the run: one turn per wait, to the transfer that ended first.
- Runs and transfers that are not held report as they end, as before.

## Consequences

The order is curl's however fast the transfers end: 40 command lines (`--parallel-max` 1, 2, 3 and
5, `N` 1, 3, 4, 6 and 8, with and without `--fail-early`) and four with two `--etag-save` groups
gave the same lines and exit code from both. A held transfer's report, and so the recording of its
failure for `--fail-early` and the run's exit code, waits until the run wants its slot.
