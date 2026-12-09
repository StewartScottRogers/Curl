# ADR-1568: The AMQP 0-9-1 client publishes in confirm mode, and a basic.nack ends the transfer with exit 55

- Status: Accepted
- Date: 2026-12-09
- Task: BL-6586 (fitness finding EXT-181)
- Decided by Claude under Stewart's delegation

## Context

The outside fitness review of 2026-12-08T2149 found that `curl -d m2 amqp://.../%2f/lim` exited 0 when the broker refused the
message (a RabbitMQ queue with `max-length` 1 and `overflow: reject-publish`): the client sent basic.publish and went on to
channel.close without asking whether the broker took the message, so the message was lost without a word. The sibling
`amqp1://` client already reports the same refusal with exit 55. Upstream curl has no AMQP, so this is judged against the
specification and RabbitMQ's publisher-confirm extension.

## Decision

Before a publish, `Amqp0ClientFlow` sends confirm.select (85.10, nowait 0) and reads confirm.select-ok (85.11). After the
basic.publish and its content it waits for the broker's verdict on delivery tag 1: basic.ack (60.80) ends the wait and the
transfer carries on to channel.close; basic.nack (60.120) ends it with `CurlExitCode.SendError` (55) and the message
"AMQP broker refused the message (basic.nack): it was not published". A verdict for another tag is skipped unless its multiple
bit is set, which covers tag 1. A channel.close in the meantime ends the transfer as for any server close; any other method is
an unexpected method (exit 8). Upload progress is reported only after the ack. The get path is unchanged. `mandatory` is not set
(ADR-1198 stands: the queue is declared first, so a publish to the default exchange is routable).

## Consequences

A publish now waits one round trip for the broker's answer. A broker that does not know confirm.select closes the channel
with 540 NOT_IMPLEMENTED, which the transfer reports as a close naming that code; RabbitMQ, the broker the client targets,
implements it. The conformance reference broker answers confirm.select and acks each publish.
