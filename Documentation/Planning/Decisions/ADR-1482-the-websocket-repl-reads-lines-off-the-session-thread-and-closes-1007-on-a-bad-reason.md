# ADR-1482 — The WebSocket REPL reads lines off the session's thread and closes 1007 on a close reason that is not UTF-8

- **Status:** Accepted
- **Date:** 2026-11-28
- **Amended by:** ADR-1490 (a pending or unsent line goes to the next session; it is no longer dropped)

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-6120.

## Context

ADR-1037 says lines are read and frames received at the same time. With `Console.In` they were not:
`ReadLineAsync` reads on the calling thread and ignores cancellation, so no frame was shown or answered until
standard input ended (fitness finding EXT-132). The finding also showed the client's close going out before a pong
it owed, and a server close whose reason is not UTF-8 answered with the server's own code.

## Decision

- Each line is awaited on a thread-pool thread, and cancelling abandons that wait. A session the server ends
  therefore ends at once while standard input stays open; the read still pending is left behind and dies with the
  process.
- Receiving starts before the first line is read, so the frames that came with the handshake response are handled,
  and their ping answered, before the end of input can send the client's close.
- A server close whose reason is not UTF-8 fails the connection (RFC 6455 section 8.1): the client sends close
  1007 and the transfer fails with exit 56 and `[WS] close reason is not UTF-8`. When the client's close has
  already gone out, no second close is sent and the transfer fails the same way.
- After the client's close it sends only pongs: a line read afterwards is dropped (section 5.5.1).
- Every ping is answered, in the order received. Section 5.5.3 lets an endpoint answer only the latest, which is
  what the shared decoder's `CompletedPing` gives and what curl's own transfer does, but a test server such as
  Autobahn (case 2.10) counts one pong per ping.

## Consequences

The end of input still sends close 1000 without waiting for the server, so a frame that arrives after the
handshake response can reach a client whose close has already gone out: its ping is still answered, but its close
is not answered with a code of its own.
