# ADR-1490 — The WebSocket REPL gives a line a session did not send to the next session

- **Status:** Accepted
- **Date:** 2026-11-28

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-6123.

## Context

ADR-1482 abandons the wait for a line when the session ends. The read stayed pending, took the next line typed and
dropped it, so with `--ws-repl` on two URLs the first line typed after the server ended the first session never
reached the second.

## Decision

- `WebSocketReplLineReader` holds the pending read and outlives a session. A session offered a line uses it up only
  once its frame is sent. A wait abandoned by the session's end, and a line (or the end of input) that arrives after
  the session has answered a server's close, stay with the reader for the next session.
- Standard input is one per process, so every hook `WebSocketReplExtension` creates shares one reader: the line is
  kept between URLs of one option group and between `--next` groups.
- Sessions running at the same time (`-Z`) take turns at the reader, so each line goes to one session.

This amends ADR-1482, where the pending read "is left behind and dies with the process" and a line read after the
client's close is dropped: it is still not sent on that session. After the user's own `/close`, or the end of input,
the session asks for no further line.

## Consequences

A line left pending when the last session ends dies with the process, as before. Which of several parallel sessions
gets a line is not defined.
