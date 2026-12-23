---
id: BL-7120
title: Do not take a NATS 100 status message as the reply of a ?request
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Nats/Curl.Extended.Protocol.Nats.UnitLibrary/NatsSession.cs, Extended/Protocols/Nats/Curl.Extended.Protocol.Nats.UnitTests]
requirement: none
created: 2026-12-22
completed: 2026-12-22
---
# BL-7120 — Do not take a NATS 100 status message as the reply of a ?request

## Goal

A `?request` answered first by a `NATS/1.0 100` status message (a JetStream idle heartbeat or flow control) does not end with that empty message as its reply.

## Context

Seen while fixing BL-7033; read from `NatsSession.DeliverAsync`, not measured. Only 503 and statuses of 400 or above are treated as statuses (ADR-1749), so a 100 would be written as an empty reply with exit 0. The request subscribes with `UNSUB 1 1`, so waiting for a later message also needs that limit looked at.

## Acceptance criteria

- [x] A unit test in `Curl.Extended.Protocol.Nats.UnitTests` pins what a `?request` answered by a 100 status does.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes
- 2026-12-22 (session lane 6): proved by test first: a 100 status was written as an empty reply with exit 0 (2 tests failed before the fix). A `?request` now passes over 100 statuses and sends no `UNSUB` limit, which the status would have used up (ADR-1764). Commit: `fix(nats): BL-7120`. Gates: 0 failing members in the Nats library.

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 18c6c086 c271975f.
- 2026-12-22: Doing -> Done. CI run 51259872135 passed on Windows, Linux and quality; macOS tests are skipped
