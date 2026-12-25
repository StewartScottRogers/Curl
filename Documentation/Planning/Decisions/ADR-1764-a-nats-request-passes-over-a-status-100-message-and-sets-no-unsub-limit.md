# ADR-1764: A NATS request passes over a status 100 message and sets no UNSUB limit

- Status: Accepted
- Date: 2026-12-22
- Task: BL-7120

Decided by Claude under Stewart's delegation.

## Context

A JetStream pull that asks for `idle_heartbeat` is sent `NATS/1.0 100 Idle Heartbeat` messages on the reply
subject while no message is ready. `?request` took the first one as its reply: empty output, exit 0. The request
subscribed with `UNSUB 1 1`, and the server counts a status message towards that limit, so passing over the
heartbeat alone would leave no subscription for the reply.

## Decision

- A `?request` passes over every `NATS/1.0 100` message and waits for the next one. `--max-time` bounds the wait;
  a server that closes first is exit 52, as before the reply.
- A `?request` sends `SUB` with no `UNSUB` limit. The transfer ends and closes the connection at the first reply,
  which ends the subscription, so a later reply from another responder is never read.
- A subscription is unchanged, as for statuses of 400 or above (ADR-1749).

## Consequences

The bytes a `?request` sends are one `UNSUB` line shorter than under ADR-1065.
