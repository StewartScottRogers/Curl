# ADR-1789: amqp1 releases a message whose body it cannot write

- Status: Accepted
- Date: 2026-12-23
- Task: BL-7039 (EXT-261)
- Amends: ADR-1062

Decided by Claude under Stewart's delegation.

## Context

ADR-1062 writes binary, strings, symbols and scalars. A body that was a map, a list or another compound value wrote
nothing, and the delivery was still accepted, so the message left the queue and was lost.

## Decision

The whole body is turned into bytes before any of it is written. A list, map, array, described value or decimal
(in an amqp-value, or as an element of an amqp-sequence) has no such form: nothing is written, the delivery is
settled released unless it came settled, and the transfer ends with exit 23 (`WRITE_ERROR`),
`AMQP 1.0 message body holds <kind>, which cannot be written; the message was not accepted`.
A timestamp is written as its milliseconds since the Unix epoch. A null writes nothing and is accepted.

## Consequences

The message stays on its node, so another consumer can take it, and this client will refuse it again. Writing
compound values as JSON was rejected: binary values, symbols and non-string keys would each need an invented rule.
