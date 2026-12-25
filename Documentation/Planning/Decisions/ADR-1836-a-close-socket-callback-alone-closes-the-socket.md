# ADR-1836: A close-socket callback alone closes the socket

- Status: Accepted; amends [ADR-0842](ADR-0842-the-socket-callbacks-and-curlinfo-activesocket-give-the-operating-system-socket.md) points 2 and 3 and [ADR-0845](ADR-0845-the-socket-option-callback-gets-an-operating-system-socket-opened-before-the-connect.md) point 2
- Date: 2026-12-23
- Decided by Claude under Stewart's delegation (BL-7243)

## Context

libcurl calls `CURLOPT_CLOSESOCKETFUNCTION` in place of `close()`, so a program closes the socket there. The engine called the callback and then shut
down and closed the same number. A number given to another thread's socket in between was that thread's socket by then. ADR-0842 accepted this because
.NET was thought to have no way to give a socket's ownership away, and so that a callback that only looks at the socket would not leak it.

Measured on .NET 10.0.16, on Windows and Linux (WSL):

- After `SafeHandle.SetHandleAsInvalid` the owning `Socket` no longer closes the socket. Disposing that `Socket` afterwards never returns on Windows, so it
  must be left alone.
- Disposing a `Socket` over the same number that does not own it ends its pending read and neither shuts the socket down nor closes it.

## Decision

- With a close-socket callback set, that callback alone closes the socket. The engine neither shuts it down nor closes it, before or after the call.
- A callback that does not close the socket leaves it open, as in libcurl, whose documentation makes closing it the callback's job.
- The engine lets go of each socket as it creates it, before the connect, and reads and writes it by number.
- The order is the same for every socket: the connection ends first (TLS close_notify sent, its use of the number over), then the callback runs and sees the
  socket open.
- Without a close-socket callback the engine closes its own sockets as before.
- The callback is given an engine number, never the real one, for a connection that still owns its socket.

## Consequences

- A program that sets the callback and does not close the socket leaks it, and its peer is not told that the connection ended. It does with libcurl too.
- A connect that is cancelled or fails after its socket opened also calls the callback, since nothing else closes that socket.
- A socket that an open-socket callback made, with no close-socket callback, is still shut down and not closed, where libcurl closes it. That is a task of its own.
