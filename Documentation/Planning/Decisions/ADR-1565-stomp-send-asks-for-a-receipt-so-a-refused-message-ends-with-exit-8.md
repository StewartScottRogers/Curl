# ADR-1565 — STOMP SEND asks for a receipt, so a message the broker refuses ends with exit 8

- Status: Accepted
- Date: 2026-12-09
- Task: BL-6587
- Supersedes: ADR-1059 (the receipt only on DISCONNECT), for the SEND exchange only
- Decided by Claude under Stewart's delegation.

## Context

The outside fitness review (EXT-182) sent to a RabbitMQ queue that refuses the message (a full queue under a `reject-publish` policy). Curl sent `SEND` and then `DISCONNECT` with a receipt, and the broker answered the `DISCONNECT` receipt: exit 0, message lost. STOMP 1.2 lets a client add `receipt` to any frame; the broker answers `RECEIPT` once it has processed the frame and `ERROR` when it refuses it.

## Decision

- `SEND` carries `receipt:send`. The flow reads one frame before it sends `DISCONNECT`: `RECEIPT` with `receipt-id:send` continues; `ERROR` ends the transfer with exit 8 and the broker's message (as any non-CONNECT `ERROR`); a `RECEIPT` for another id or any other frame is exit 8 "Unexpected STOMP ... frame"; a closed connection is exit 56.
- `DISCONNECT` keeps `receipt:disconnect` and its wait, unchanged.
- A broker that never sends the receipt for `SEND` no longer stalls until `-m`: the wait is bounded by its own five-second timeout, exit 28 (ADR-1606, BL-6672, which amends this bullet; it first accepted the stall as the specification's behaviour).
