---
id: BL-7090
title: Confirm delivery before mqtt5 and nats acknowledge a message
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Mqtt5, Extended/Protocols/Nats]
requirement: none
created: 2026-12-22
completed: 2026-12-22
---
# BL-7090 — Confirm delivery before mqtt5 and nats acknowledge a message

## Goal

mqtt5 and nats acknowledge a message only once its body reached the output, as stomp does.

## Context

Left over from BL-6989 (ADR-1692). ADR-1688 gave stomp `OutputDeliveryConfirmation.FlushConfirmingDeliveryAsync`; these two do not call it, so a failed write can still lose an acknowledged message. BL-7028 is the same for amqp and amqp1.

## Acceptance criteria

- [x] A test for each shows no acknowledgement is sent when the write to stdout or to `-o` fails.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- mqtt5 now calls `OutputDeliveryConfirmation.FlushConfirmingDeliveryAsync` (ADR-1688) before PUBACK or PUBREC; QoS 0 is unchanged. No new ADR.
- nats (core NATS) sends no acknowledgement, so there was none to hold back. Found on the way: a failed output write ended with exit 56 "connection reset"; it now ends with exit 23. Commit: `fix(mqtt5,nats): BL-7090`.
- Not run against a real MQTT or NATS broker; unit tests with scripted connections.

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 017e6dc5 c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51243180663 passed on Windows, Linux and quality; macOS tests are skipped
