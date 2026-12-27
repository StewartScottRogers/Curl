# ADR-1981: A cut reply head keeps the last header line curl would have refused

- **Status:** Accepted
- **Date:** 2026-12-26

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-7404. It corrects ADR-1778.

## Context

curl 8.24.0 holds a whole header line until the next byte shows whether it is continued, and only then judges it. Measured
with its official Windows build through `Record-CurlExchange.ps1`, the same over `ws` and HTTP/1.1, when the peer closes with
nothing after the line:

- A second, different `Location` and a line with a carriage return inside it are kept: exit 0, the line in `-D`, `-v` and
  `%{num_headers}`.
- A colon-less line is dropped from `-D` and shown by `-v` (ADR-1965).

ADR-1778 and BL-7127 had every refused last line dropped. Linux curl 8.24.0 was not measured: no build of it was to hand.

## Decision

Curl does as measured: only a colon-less last line is dropped; any other is kept, unrefused. The same line followed by a byte
that does not continue it is refused as before.

## Consequences

- The HTTP handler judges a header line it would refuse only once the next byte is in, so a server that stops after one now
  times out under `-m` (exit 28), as curl does, instead of failing at once.
- The `ws` reader judges a header line once a byte of the next one is in, so it refuses a held-open head at once, as curl
  does, and it frames a cut head by the lines curl acts on: a `Content-Length` above zero ends it with exit 18 (BL-7447).
- A last line cut after its carriage return is a header like any other kept one; a colon-less one draws
  `Invalid response header` (BL-7443).
- curl 8.24.0 on Linux, measured in BL-7447, gives the same results as on Windows.
