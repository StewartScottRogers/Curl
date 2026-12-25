# ADR-1946: On Linux a plaintext write sends into free room at least once a second, as libcurl does

- Status: Accepted
- Date: 2026-12-24
- Decision: Decided by Claude under Stewart's delegation (BL-7219)

## Context

Measured 2026-12-24 in WSL Ubuntu, curl 8.24.0 against Curl built from this branch, `-Y 1`, loopback mocks:

| Upload | curl `-y 2` / `-y 5` | Curl before |
| --- | --- | --- |
| SMTP, 32 MB, server stops for 12 s after `354` | exit 0, whole mail, 12.1 s | exit 28 at 8.0 / 12.0 s |
| SMTP, server stops for 60 s | exit 28 at 20.1 / 23.1 s | not measured |

Linux reports a socket writable only once a third of its send buffer is free, but `send` takes any free room. libcurl wakes once
a second for its speed check and sends then, so the bytes of an upload go on moving for some seconds after the server stops
reading. .NET's asynchronous send waits for writability, so nothing moved.

## Decision

On Linux `StreamConnection.WriteAsync` waits before each send until the socket is writable or one second has passed (no wait when it
is writable), then sends what the socket takes without blocking (`SendsAsSpaceFrees`, `WaitForRoomToSend`). So a socket that is not
writable gets one send a second, of at most one of the handler's buffers, as curl's `--trace-time` shows curl 8.24.0 doing: 65536
bytes each second for 12 s after the server stopped. Sending into all the free room at once was tried and ended at 9 to 13 s,
because the room that curl uses over 12 s was used up in the first one. Windows and macOS keep the stream's write.
## Consequences

- A thread of the pool is held while a socket's send buffer is full.
- TLS uploads write through the stream under the TLS layer, not through `StreamConnection`, so they are unchanged and not measured.

## Alternatives considered

- **Lengthen the speed time on Linux.** It would guess a number that depends on the buffers. Rejected.
- **Cancel the pending send each second and send again.** A cancelled .NET send does not say how many bytes left. Rejected.
