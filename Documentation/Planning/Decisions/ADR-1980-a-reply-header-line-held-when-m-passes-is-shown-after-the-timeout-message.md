# ADR-1980: A reply header line still held when `-m` passes is shown after the timeout message

- **Status:** Accepted
- **Date:** 2026-12-26

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-7401. It amends ADR-1965.

## Context

curl 8.24.0 holds a whole header line until the next byte shows whether it is continued. Measured with its official Windows
build through `Record-CurlExchange.ps1`, the same over `ws` and HTTP/1.1, with a server that stops and holds the connection:

- A colon-less line is not part of the head. `-v` shows it, with `Invalid response header`, after the
  `Operation timed out` message and before `closing connection #N`.
- A line that never ended is shown the same way, without `Invalid response header`.
- A byte that does not continue a colon-less line has it refused at once (exit 8, `Header without colon`).
- `%{num_headers}` counts the headers of a head `-m` cut.

Linux curl 8.24.0 was not measured: no build of it was to hand.

## Decision

Curl does the same. The HTTP handler writes the timeout message itself, so it reports the held line after it. The `ws`
handler's cancellation is worded by the engine, so it hands the line to the engine on the exception, under the existing
`Curl.Engine.HeadBytesHeldAtTimeout` key and a new `Curl.Engine.HeadInfoLineAtTimeout` key for the `-v` line that follows it.

## Consequences

- The engine counts no head byte shown after the `Operation timed out` message in `%{size_header}` or `%{response_code}`;
  the handler's report holds the lines that are part of the head.
- The `ws` reader keeps a colon-less header line only once the next byte is in, and judges it then.
- A whole header line with a colon that no byte showed whole is shown after the message too, over both, and is never acted
  on (BL-7444; curl 8.24.0 on Linux gave the same order in 80 of 80 runs, so it does not depend on timing). Both platforms
  were measured by then.
