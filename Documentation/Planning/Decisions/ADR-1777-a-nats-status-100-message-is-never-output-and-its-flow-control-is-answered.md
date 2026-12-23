# ADR-1777: A NATS status 100 message is never output, and its flow control is answered

- Status: Accepted
- Date: 2026-12-23
- Task: BL-7132

Decided by Claude under Stewart's delegation.

## Context

A subscription wrote a `NATS/1.0 100` message (a JetStream push consumer's idle heartbeat or flow control
request) as an empty line and counted it towards `?count`. Extends ADR-1764, which covers `?request`.

## Decision

- A status 100 message is neither written nor counted, by a subscription as by a request. JetStream's client
  libraries likewise keep these from the application.
- When it has a reply subject, or a `Nats-Consumer-Stalled` header naming one, an empty message is published
  there, as the server sends no more until it is.
- A subscription sends no `UNSUB` limit, because the server counts status messages towards it and would stop
  short of `?count`. This replaces that part of ADR-1065.

## Consequences

Messages that arrive after the `?count`th are read by no one; the connection closes.
