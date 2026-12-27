# ADR-1985: A dialled socket is bound to any port before it connects, off Windows

Decided by Claude under Stewart's delegation, 2026-12-26 (BL-7355).

## Context

curl's `-v` line of a refused connect names the local address and port: `from 127.0.0.1 port 59884` on Linux. .NET gives
no `Socket.LocalEndPoint` for a socket whose connect failed unless the socket was bound first (measured on Linux,
2026-12-26: null unbound, `127.0.0.1:35531` when bound to `0.0.0.0:0`). On Windows .NET binds every socket itself before
connecting, so the line already had the port there. curl itself does not bind; it reads the local end while the connect
is in progress, which .NET offers no call for.

## Decision

Off Windows, `TcpDialer` binds a not yet bound socket to any address and port 0 of its family before it connects.

## Consequences

A failed connect names its local end on Linux as curl does. The system picks the local port at bind time rather than at
connect time, so it cannot share one port between connections to different destinations: that matters only with tens of
thousands of connections open at once, and is what .NET already does on Windows. macOS takes the same path; its line was
not measured.
