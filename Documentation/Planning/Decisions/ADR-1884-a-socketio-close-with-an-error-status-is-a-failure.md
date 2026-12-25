# ADR-1884: A socketio Close frame with an error status is a failure

- Status: Accepted
- Date: 2026-12-24
- Task: BL-7281 (fitness finding EXT-250)

Decided by Claude under Stewart's delegation.

## Context

ADR-1749 treated any WebSocket Close frame as the normal end of a `socketio` stream, so a server that closed with
1011 (internal error) after some events left exit 0 and a script could not tell the stream was incomplete.

## Decision

A `socketio` run ends normally on a Close frame with status 1000 (normal closure), 1001 (going away) or no status
(RFC 6455 section 7.4.1). Any other status is exit 8, `Socket.IO server closed the WebSocket with status <n>`,
before or after the namespace connects; the events received stay written. After a Socket.IO disconnect or an
Engine.IO close the stream has already ended, and the Close that follows is not judged.

## Consequences

A server that closes with another status for a routine reason, such as 1012 (service restart), now gives exit 8.
`signalr` is unchanged (ADR-1749).
