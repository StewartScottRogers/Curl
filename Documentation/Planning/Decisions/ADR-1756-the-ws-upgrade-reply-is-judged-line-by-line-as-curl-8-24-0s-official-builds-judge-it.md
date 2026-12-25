# ADR-1756: The `ws` upgrade reply is judged line by line as curl 8.24.0's official builds judge it, and what was read of a failed reply is kept

- **Status:** Accepted
- **Date:** 2026-12-22

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-7013 (fitness finding STD-540). It amends
ADR-0128, whose status-line refusals were measured with curl 8.21.0.

## Context

A `103` followed by a failure left `-D` empty and `-w` with `000`. Measured with curl 8.24.0's official Windows build (LibreSSL,
nghttp2 1.71.0) through `Record-CurlExchange.ps1`:

- Every whole head line read is written to `-D` and counted in `%{size_header}`, however the reply then ends: closed (52), a garbage
  line after a `1xx` head (8 `Invalid status line`, not 1), a refused line, or `-m` (28). `%{http_code}` is the last whole status
  line's code.
- `HTTP/2` or `HTTP/3`, a blank, three digits and a blank is exit 8, `Version mismatch (from HTTP/1 to HTTP/2)`, and the line is not
  written. Any other line naming 2 or 3 (`HTTP/2 200`, `HTTP/2.0 101`) is taken as `HTTP/1.0 200`: `Refused WebSocket upgrade: 200`.

## Decision

- Curl does the same, on every platform. Curl's HTTP handler answers a first `HTTP/2 200 OK` over HTTP/1.1 on Windows with the
  Schannel build's exit 1 (upstream test1704); the `ws` upgrade does not, because the finding is measured against the official 8.24.0
  builds (ADR-1641) and no 8.24.0 Schannel build exists to say otherwise.
- The HTTP handler also writes the head lines read to `-D` when `-m` ends the wait, and carries the `1xx` heads with every failure of
  the status line that follows them, so HTTP/1.1, HTTP/2 and HTTP/3 report the `103`.

## Consequences

- A status line is refused as soon as it is whole, not when its head ends.
- Not matched when this was decided (since fixed by BL-7127, ADR-1778, and BL-7128): a final head cut off by the peer closing is exit 52 for `ws` (and for an unasked `101` over HTTP), where curl 8.24.0
  takes it as complete; and curl writes a head with a status code below 100 before refusing it, which `ws` does not. Both are filed
  as tasks.
