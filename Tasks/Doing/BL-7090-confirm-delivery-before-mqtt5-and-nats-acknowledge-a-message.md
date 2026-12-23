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
completed:
---
# BL-7090 — Confirm delivery before mqtt5 and nats acknowledge a message

## Goal

mqtt5 and nats acknowledge a message only once its body reached the output, as stomp does.

## Context

Left over from BL-6989 (ADR-1692). ADR-1688 gave stomp `OutputDeliveryConfirmation.FlushConfirmingDeliveryAsync`; these two do not call it, so a failed write can still lose an acknowledged message. BL-7028 is the same for amqp and amqp1.

## Acceptance criteria

- [ ] A test for each shows no acknowledgement is sent when the write to stdout or to `-o` fails.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 017e6dc5 c271975f efc6e1b7.
