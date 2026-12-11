# ADR-1580: The AMQP clients send every message durable: delivery-mode 2 and header durable=true

- Status: Accepted
- Date: 2026-12-10
- Task: BL-6667 (fitness finding EXT-196)
- Decided by Claude under Stewart's delegation

## Context

The outside fitness review of 2026-12-10T1200 found that an `amqp1://` or `amqp://` publish that exited 0 left a message the
broker lost on restart: the AMQP 0-9-1 client sent `Amqp0BasicProperties.None` (no delivery-mode, so non-persistent) and the AMQP
1.0 client sent a bare data section (no header, so durable defaults to false). The same clients create a missing queue durable
and, since ADR-1568, wait for the broker to confirm the message, so an accepted message is expected to outlive the broker.
Upstream curl has no AMQP; this is judged against the specifications (0-9-1 section 1.8.2 delivery-mode, 1.0 Part 3
section 3.2.1 header durable).

## Decision

Every message is sent durable. `Amqp0ClientFlow` publishes with delivery-mode 2 (persistent) and `Amqp1ClientFlow` begins
each message with a header section holding `durable` true, before the data section. There is no option to send a transient
message: a transfer that reports success must not lose its data to a restart.

## Consequences

A message costs the broker a disk write; the header adds a few bytes to each amqp1 transfer. Received messages are read
unchanged (a header section was already accepted when reading).
