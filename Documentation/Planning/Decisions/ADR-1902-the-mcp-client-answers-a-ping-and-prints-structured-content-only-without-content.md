# ADR-1902: The MCP client answers a server's `ping`, and prints `structuredContent` only when there is no content

- Status: Accepted
- Date: 2026-12-24
- Task: BL-7207
- Decided by Claude under Stewart's delegation.
- Amends ADR-1031 and ADR-1033, which skip every server request.

## Context

Fitness findings EXT-298 and EXT-299. A server's `ping` went unanswered, so a server that waits for the reply stalled the
transfer until `-m` ended it (MCP 2025-06-18, "Utilities > Ping": the receiver must respond promptly with an empty
response). A tool result with an empty `content` and a `structuredContent` object printed nothing, with exit 0.

## Decision

- A `ping` request with a string or number id is answered with `{"jsonrpc":"2.0","id":<id as sent>,"result":{}}`.
  Over stdio it is written on the server's standard input. Over Streamable HTTP, when it arrives in an event stream, it
  is POSTed on a second connection, which is closed once the server answers 202; any other status ends the transfer as
  for any notification (exit 8). Other server requests are still skipped: the client declares no capability for them.
- A result with no content items prints its `structuredContent` object as received, on one line of output. A result with
  content items prints only those, since the specification asks a server to repeat structured content as text and
  printing both would show it twice. A `structuredContent` that is not an object is a malformed result (exit 8).

## Consequences

`FitnessExt298And299Tests` pins both.
