# ADR-1600 - an mqtt5 publish goes at QoS 1 and fails on a PUBACK failure reason code

- **Status:** Accepted
- **Date:** 2026-12-10
- **Task:** BL-6662

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-6662.

## Context

Fitness finding EXT-194: `curl -u mu:mupw mqtt5://broker/ro/a -d refused` against a broker whose ACL denies the topic exited 0
and the message was lost. The client published at QoS 0 and sent DISCONNECT at once, and MQTT 5 reports a refused publish only
through the PUBACK (or PUBREC) of a QoS 1 (or 2) publish (section 3.4.2.1, reason code 0x87 Not authorized). The extended
`amqp`, `stomp` and `amqp1` publishes already fail on a refusal.

## Decision

- `-d` and `-T` publish at QoS 1 with Packet Identifier 1 (the only publish in the flow), then wait for the PUBACK. A failure
  reason code (0x80 and above) ends the transfer with exit 8 and `MQTT 5 PUBACK reason code 0x87 NotAuthorized`, as ADR-1049
  maps every other refusing reason code; the client sends no DISCONNECT after it, as for a refused SUBACK. A success code,
  including 0x10 No matching subscribers, is exit 0 and DISCONNECT 0x00.
- When the CONNACK returns Maximum QoS 0 the publish goes at QoS 0 with no Packet Identifier and no PUBACK is awaited
  (MQTT-3.2.2-11: no QoS above the maximum).
- QoS 2 is not used: QoS 1 already tells the user whether the broker took the message, and costs one round trip.

## Consequences

- A publish takes one more round trip; a broker that never answers a QoS 1 PUBLISH ends at `-m`'s deadline like any other stall.
- The conformance reference broker and WebSocket reference server answer a PUBLISH with a success PUBACK unless a case names a
  responder; `Mqtt5-PublishSubscribe.md` and `Mqtt5.md` rows for QoS 1 senders are now covered rather than `n/a`.
