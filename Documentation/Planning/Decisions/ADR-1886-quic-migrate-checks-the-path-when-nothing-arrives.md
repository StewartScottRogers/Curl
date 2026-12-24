# ADR-1886: --quic-migrate checks the path when nothing arrives, and sends a PING

- Status: Accepted
- Date: 2026-12-23
- Decided by Claude under Stewart's delegation (BL-7177)
- Amends ADR-1150

## Context

ADR-1150 moves a QUIC connection when a send or receive fails with a local path socket error. A client that is only
receiving sends nothing once the path is lost: no data arrives, so no acknowledgement goes out, nothing fails, and the
server never learns a new address. The download ran into the time limit, while an upload under the same loss completed.

## Decision

- `IPathCheckingDatagramChannel` (in the protocol abstractions) is a datagram channel with a quiet time and a path
  check. When nothing has arrived from the server for that time, `QuicConnection` has the path checked and sends a
  1-RTT PING, again each quiet time while nothing arrives. A channel without the interface behaves as before.
- `MigratingDatagramChannel` is one, with a quiet time of 1 second. Its check opens a channel through curl's connector
  and moves to it when its local address is another than the one the current channel was opened with; opening a UDP
  channel sends nothing. An unspecified address (no route) never moves.

The PING is what tells the server: RFC 9000 section 9.3 moves a path on a new non-probing packet, so replaying an
already sent datagram, which the server discards as a duplicate, would not do.

## Consequences

With `--quic-migrate`, a connection idle for a second sends a PING every second. Without it nothing changes.

## Verified

With the built curl on Linux, two paths between network namespaces and an nginx HTTP/3 server: a download whose first
path is cut finishes over the second with `--quic-migrate`, and times out without it (BL-7177).
