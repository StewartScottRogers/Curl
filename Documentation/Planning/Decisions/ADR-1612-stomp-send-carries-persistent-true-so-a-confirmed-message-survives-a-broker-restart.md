# ADR-1612 — A stomp SEND carries `persistent:true` so a message the broker confirmed survives a restart

- Status: Accepted
- Date: 2026-12-10
- Task: BL-6701
- Decided by Claude under Stewart's delegation.

## Context

EXT-203: `stomp://` SEND frames carried only `destination`, `content-length`, `content-type` and `receipt`. RabbitMQ and Artemis then store the message non-persistent, so a SEND that exited 0 after its RECEIPT was lost when the broker restarted, while amqp (delivery-mode 2) and amqp1 (`durable=true`) messages survived (ADR-1580).

## Decision

- Every `SEND` frame the flow builds carries `persistent:true`, a header both brokers honour.

## Consequences

A message confirmed by RECEIPT is as durable as one published over amqp or amqp1.
