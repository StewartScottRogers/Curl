# ADR-1749: An exchange a peer ends early is a failure, not an empty success

- Status: Accepted
- Date: 2026-12-22
- Task: BL-7033 (fitness finding EXT-250)

Decided by Claude under Stewart's delegation.

## Context

`socketio`, `signalr`, `nats` and `amqp1` exited 0 (or wrote bytes the peer had withdrawn) when the peer ended
the exchange before the result was whole, so a script could not tell a missing result from an empty one.

## Decision

- `socketio`: once connected, a connection that ends with no WebSocket Close frame, no Engine.IO close and no
  Socket.IO disconnect is exit 8, `Socket.IO server closed the connection without a WebSocket Close frame`, as
  `signalr` already answers a cut WebSocket. The events received stay written.
  A Close frame ends the run normally only with status 1000, 1001 or none; any other status is exit 8 (ADR-1884).
- `signalr`: with a call (`-d` or `-T`), a hub Close message or WebSocket Close that arrives before the call's
  Completion is exit 8, `SignalR hub closed the connection before the call completed`. Without a call, a Close
  stays the normal end. A Close message carrying an error stays exit 22.
- `nats`: a `?request` answered with a status of 400 or above (a JetStream pull's 404 `No Messages` or 408
  `Request Timeout`) is exit 56, the code 503 already gives, naming the status. A subscription is not affected:
  a wildcard one can see status messages meant for another client.
- `amqp1`: a transfer with `aborted` set is exit 8, `Weird server reply: AMQP 1.0 sender aborted the delivery`;
  nothing of the delivery is written and no disposition is sent (AMQP 1.0 Part 2 section 2.7.5: an aborted
  delivery is discarded and implicitly settled). The client does not grant a second credit to wait for another.

## Consequences

A script that relied on exit 0 from a cut `socketio` stream or an unfinished hub call now sees a failure.
