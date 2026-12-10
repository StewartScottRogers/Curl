# ADR-1606 — A STOMP SEND waits five seconds for its receipt, then ends with exit 28 naming the missing receipt

- Status: Accepted
- Date: 2026-12-10
- Task: BL-6672
- Amends: ADR-1565 (its acceptance of a stall when the broker never answers the SEND)
- Decided by Claude under Stewart's delegation.

## Context

EXT-182 still reproduced in part: RabbitMQ with a `reject-publish` overflow policy answers a refused `SEND` with neither `RECEIPT` nor `ERROR`. ADR-1565 accepted the stall that follows, so without `-m` the transfer never ended and with `-m` it said only "Operation timed out".

## Decision

- The wait for the `SEND`'s `RECEIPT` has a timeout of its own, five seconds (`StompClientFlow.SendReceiptTimeout`), independent of `-m` and measured on the injected `TimeProvider`.
- When it expires the transfer ends with exit 28 (operation timed out) and the message `STOMP broker sent no receipt for the SEND: the message may not have been stored`. `-m` shorter than five seconds still ends the transfer first, with its own timeout.
- A `RECEIPT`, an `ERROR` or a closed connection inside the five seconds behaves as ADR-1565 says; a good `SEND` still exits 0. The `DISCONNECT` receipt wait is unchanged.
