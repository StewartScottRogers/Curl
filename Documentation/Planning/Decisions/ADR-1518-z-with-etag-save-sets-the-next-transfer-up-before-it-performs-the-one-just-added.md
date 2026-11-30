# ADR-1518: `-Z` with `--etag-save` sets the next transfer up before it performs the one just added

- Status: Accepted
- Date: 2026-11-29
- Task: BL-6166
- Decided by Claude under Stewart's delegation

## Context

curl 8.22.0 sets a `-Z` transfer up as soon as it has added the one before it, so the
`--etag-save` warning of a transfer past the first batch comes before the failure line of the one
before it. Curl set it up only once a slot was free for it. Measured 2026-11-29 (Windows, Schannel
build), nothing listening on port 1, `--next --etag-save nodir/x` before the last URL: with
`--parallel-max 1` and four URLs the lines are `7`, `7`, warning, `7`; with `--parallel-max 2` and
five URLs, `7`, `7`, warning, `7`, `7`; with `--fail-early` the transfer is never set up and nothing
warns.

Moving the setup ahead of the wait for a slot is not enough on its own: a refused loopback connect
ends in about a millisecond, sooner than the next transfer's setup, and its failure line came first.

## Decision

- A transfer's ETag files are set up before it waits for a slot, unless the run has ended or failed
  early.
- When the transfer's option group or a later one has `--etag-save`, a transfer just added is held
  (`ParallelTransferQueue.HoldAddedTransfer`) and performed once the next is set up, or the run
  waits for a transfer to end. curl too sets the next one up between adding a transfer and
  performing it.
- A `telnet` session is never held, as the start of the next transfer waits for it.
- Runs without `--etag-save` start their transfers as before.

## Consequences

With `--parallel-max 1` the order is curl's however fast a transfer ends. Above 1, this decision
alone let a transfer that was already running end, and report, while the next was being set up;
curl handles one ended transfer at a time and sets the next up between two, which ADR-1522 does.
