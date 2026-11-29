# ADR-1513: `-Z --fail-early` reports only the transfers curl sets up

- Status: Accepted
- Date: 2026-11-29
- Task: BL-6163
- Decided by Claude under Stewart's delegation

## Context

When a failure ended a `-Z --fail-early` run, Curl reported every later URL with the first failure's
code and its own `%{xfer_id}` and `%{conn_id}` (ADR-0127, rows 12 and 13, measured on curl 8.21.0).
curl 8.22.0 (Schannel), measured 2026-11-29 against a refusing port, reports only the transfers it
has set up: those it added, at most `--parallel-max`, and one more.

- `--parallel-max 1`, `2` and `3` with seven URLs print two, three and four `-w` lines. With the
  default limit and four URLs all four are added and reported with their own numbers.
- The one past the limit prints `%{xfer_id}` and `%{conn_id}` `-1`, no `%{scheme}` or `%{referer}`,
  the first failure's code and generic text, its `-o` name, and `%{url_effective}` as the tool gave it
  the URL (`u2.invalid/2`, with a `-G` query appended, no guessed scheme).
- It is the same one across `--next` groups and inside a glob. No later URL is reported.
- Transfers to the failed one's host that waited for its connection connect once it fails, in URL
  order, and report their own result (exit 7), not exit 42.

## Decision

1. `ParallelRun` counts transfers coming to their start. After a `--fail-early` failure, a transfer
   past the first `--parallel-max` is reported as above and ends every further start, so no later URL
   is expanded, set up or reported. Rows 12 and 13 of ADR-0127 now read as curl 8.22.0 prints them.
2. A transfer within the first `--parallel-max` that the failure keeps from starting is still reported
   as before.
3. `ParallelHostQueue.Leave` for a failed transfer frees the transfers waiting at its host in the
   order they waited (ADR-0768's reordering is for a success on a closed connection), and cancelling
   their wait, as `--fail-early` does at once, no longer stops them. The abort a second later still
   does. A transfer waiting for another host is still cancelled and reported as aborted (exit 42), as
   before.
4. A fatal failure without `--fail-early` is unchanged: it was not measured here.

## Consequences

Curl no longer touches the files of URLs past the one extra transfer once `--fail-early` has ended the
run, as curl never sets them up.
