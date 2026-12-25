# ADR-1778: A `ws` or HTTP/1.x reply head cut off by the peer's close ends the transfer as curl 8.24.0 ends it

- **Status:** Accepted
- **Date:** 2026-12-23

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-7127. It amends ADR-0128 and ADR-1756.

## Context

Measured with curl 8.24.0's official Windows build through `Record-CurlExchange.ps1`, the same over `ws` and HTTP/1.1. Once a
status line is whole, a close before the head's empty line ends the head:

- A final (non-`1xx`) head is complete: exit 0, the whole lines in `-D`, `-w` and `%{num_headers}`. `-f` fails nothing (it fails
  at the empty line), `--fail-with-body` still exits 22, and a `Content-Length` is not waited for over `ws`.
- A `1xx` head, `101` included, is exit 52 when a lone carriage return ended it, or when it holds a header and the close fell
  between lines; otherwise (status line only, or an unfinished line) it is exit 0.
- An unfinished line starting with a blank drops the header it would have folded into.
- A last header line with no colon that nothing followed is dropped, not refused.

## Decision

Curl does the same. None of it is recorded as an upstream defect: every answer succeeds or reports an empty reply, and scripts
depend on the exit code.

## Consequences

- A `ws` transfer whose head is cut ends without upgrade or refusal and writes `shutting down connection`.
- Not matched, filed as a task: HTTP still refuses a colon-less last line at the close with exit 8, and `ws` `-v` does not show
  the header a blank dropped.
