# ADR-1610 — A refused publish reports the body bytes it sent as its upload size, whether `-d` or `-T` supplied the body

- Status: Accepted
- Date: 2026-12-10
- Task: BL-6669
- Decided by Claude under Stewart's delegation.

## Context

EXT-198: when a `nats://`, `amqp://` or `amqp1://` publish failed, `%{size_upload}` depended on how the body was given. The handlers returned a failure without an upload size, so the engine filled it in: the upload stream's position for `-T` (everything read, so 2097152 for a NATS payload that was never sent) and 0 for `-d`, whose post data the engine counts for a failure only on `http` and `https`.

## Decision

- On every failure after the connection opened, the three handlers put a report on the result with `UploadSizeIsFinal` set and `UploadSize` equal to the body bytes they sent to the server, so the engine keeps it.
- NATS counts the payload from the moment its `PUB` line is written, so a payload over the server's `max_payload`, refused before any write, reports 0. AMQP 0-9-1 counts the body once `basic.publish` and its content are sent, and AMQP 1.0 once every transfer frame of the message is sent, so a `basic.nack` or a rejected disposition reports the whole body for `-d` and `-T` alike.
- A success is unchanged: the engine reports the post data or the bytes the upload stream gave.

## Consequences

`%{size_upload}` and `%{speed_upload}` after a refused publish match for either way of supplying the body and count only bytes sent.

## Addendum (BL-6715)

The same rule now holds for the other four publish handlers. `mqtt5://` (and `mqtt5+ws://`) counts the payload once its PUBLISH packet is written, so a publish the client refused for the server's Maximum Packet Size reports 0 and a PUBACK refusal reports the whole payload. `stomp://` counts the body once its `SEND` frame is written, `redis://` the body argument once its command is written (a NOPERM reply reports the whole body), and `kafka://` the record value once each Produce request is written (a refused record reports its whole value).