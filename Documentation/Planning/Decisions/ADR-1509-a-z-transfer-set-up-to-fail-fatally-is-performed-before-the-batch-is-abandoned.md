# ADR-1509: A -Z transfer set up to fail fatally is performed before its batch is abandoned

- Status: Accepted
- Date: 2026-11-29
- Task: BL-6146

Decided by Claude under Stewart's delegation.

## Context

Since BL-5469, Curl judged a `-Z` first batch's `rtsp` `Session` header (exit 43) and unknown
`telnet` `-t` option (exit 48) while setting the batch up, and abandoned the batch without
connecting. Measured on curl 8.22.0 (`ucrt64`, Windows) on 2026-11-29:

- With the failing transfer's port refusing connections, with or without `--next`, curl exits 7,
  reports every transfer's own failure and writes every transfer's `--libcurl` option lines.
- With a server listening, the failing transfer is reported first with its message and every other
  one as aborted (exit 42); the `--libcurl` source holds the option lines of every transfer of the
  first batch, in set-up order, and no `curl_easy_perform`.

So curl meets the failure only once the transfer has connected.

## Decision

1. When a held transfer is set up to fail fatally, the runner notes the whole batch in the
   `--libcurl` source in set-up order, then performs that transfer before it starts the others.
2. If it fails fatally, the batch is abandoned as before.
3. If it ends any other way, the transfers before it are started and waited for, its end is
   reported and recorded as any transfer's, and the transfers after it start.

The protocol handlers already judge both faults after connecting, so no handler changed, and no
probe connection that a server could see is made.

## Consequences

- The six refused-port and five listening-server command lines measured give curl's exit code,
  standard output, standard error and `--libcurl` bytes.
- The others do not run beside the candidate while it connects, so a slow connect delays them.
- When the candidate does not fail fatally, its report waits for the transfers before it, where
  curl's order depends on which connection answers first.
- Only the first such transfer of a batch is performed first; a later one fails, if it connects,
  as any running transfer does.
