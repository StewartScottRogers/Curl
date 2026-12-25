---
id: BL-7132
title: Decide what a nats subscription writes for a NATS 100 status message
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Nats/Curl.Extended.Protocol.Nats.UnitLibrary/NatsSession.cs, Extended/Protocols/Nats/Curl.Extended.Protocol.Nats.UnitTests]
requirement: none
created: 2026-12-22
completed: 2026-12-23
---
# BL-7132 — Decide what a nats subscription writes for a NATS 100 status message

## Goal

A `nats` subscription does with a `NATS/1.0 100` message what a decision and a test pin.

## Context

Read from `NatsSession.IsPassedOver` while doing BL-7120, not measured: a subscription writes a `NATS/1.0 100` message (a JetStream push consumer's idle heartbeat or flow control) as an empty line and counts it towards `?count`. A flow control message also expects a reply.


## Acceptance criteria

- [x] A unit test in `Curl.Extended.Protocol.Nats.UnitTests` pins what a subscription does with a 100 status message.

## Notes

Measured with the new tests before the fix: a subscription wrote an empty line for a status 100 message and counted it. It now writes and counts nothing, answers flow control, and sends no UNSUB limit (ADR-1777). No live nats-server was used.

## Log

- 2026-12-22: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 3a70782f.
- 2026-12-23: Doing -> Done. CI run 51291640321 passed on Windows, Linux and quality; macOS tests are skipped
