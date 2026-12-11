# ADR-1593 — A one-segment STOMP URL path names a slashless destination

- Status: Accepted
- Date: 2026-12-10
- Task: BL-6666
- Amends: ADR-1059 (the destination is the URL path as written)
- Decided by Claude under Stewart's delegation.

## Context

The outside fitness review (EXT-195) sent to `stomp://127.0.0.1:28562/sq` on Artemis. Curl used the whole URL path, `/sq`, as the destination, so the message landed on an auto-created address `/sq` and the queue `sq` stayed empty, with exit 0. No URL form reached a destination named without a slash. STOMP destinations are opaque to the protocol; Artemis and ActiveMQ name queues without a slash, RabbitMQ requires `/queue/...`. amqp1 already takes the path without its leading slash.

## Decision

- A path of one segment (`/sq`) names the destination `sq`.
- A path that starts `//` names the destination with one leading slash removed (`//sq` is `/sq`, `//queue/sq` is `/queue/sq`), so a destination that keeps its leading slash and has one segment stays reachable.
- Any other path (`/queue/sq`, `/topic/a`) is the destination as written, so RabbitMQ's `/queue/...` forms are unchanged.
- The rule applies to the path before percent-decoding, so `/%2Fsq` names `/sq`.
- A slashless destination of several segments (`queue/sq`) has no URL form; the broker-side names that matter (Artemis addresses) are single names.

`--extended-help` for stomp states the three forms.
