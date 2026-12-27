# ADR-1995: On Linux the end behind a held-up write is checked for a reset

- Status: Accepted
- Date: 2026-12-27
- Decided by Claude under Stewart's delegation.

## Context

When a server resets a connection while an upload is held up, curl 8.24.0 on Linux ends with exit 56, `Recv failure:
Connection reset by peer`. Linux tells one call only of the reset. Where that is the waiting send, the read finds a bare
end, and Curl reported an empty reply (52), a missing `close_notify` (56) or an HTTP/2 framing error (16) (BL-7381).
Waiting for the write to fail was tried one layer up and answered in 7 runs of 20, since the read often ends first.

## Decision

After a read returns the end while the last write was held up, `StreamConnection` asks the socket's TCP state
(`TCP_INFO`). `TCP_CLOSE` with this end's send side still open means the connection was reset, and the read fails as a
reset. A peer's close leaves `CLOSE_WAIT`. Nothing waits and nothing is judged from timing.

## Consequences

Only Linux is asked; Windows and macOS already answer as curl does or were not measured to differ.
