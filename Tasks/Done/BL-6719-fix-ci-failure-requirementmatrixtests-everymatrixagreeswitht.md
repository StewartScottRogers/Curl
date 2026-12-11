---
id: BL-6719
title: Fix CI failure RequirementMatrixTests.EveryMatrixAgreesWithTheTestsThatCarrySpecRequirement on Windows, Linux and macOS
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Conformance/Extended/Curl.Conformance.Extended.UnitTests/Amqp0/Messaging/Amqp0MessagingTests.cs, Documentation/Conformance/Extended/Amqp0-Messaging.md]
requirement: none
created: 2026-12-11
completed: 2026-12-11
---
# BL-6719 — Fix CI failure RequirementMatrixTests.EveryMatrixAgreesWithTheTestsThatCarrySpecRequirement on Windows, Linux and macOS

## Goal

The Extended requirement matrix test passes: Amqp0-Messaging.md agrees with the tests carrying [SpecRequirement].

## Context

CI run 48728947994 at commit 051e9427db. BL-6702 (4a2808655a, EXT-204) changed row Amqp0:AMQP091-1.8.3.13-1 to prose naming no test.

## Acceptance criteria

- [x] Row 1.8.3.13-1 names a test that carries it, and that test asserts the ack delivery tag.
- [x] RequirementMatrixTests.EveryMatrixAgreesWithTheTestsThatCarrySpecRequirement passes.
- [x] The whole Curl.Conformance.Extended.UnitTests fast suite passes.

## Notes

## Log

- 2026-12-11: Created.
- 2026-12-11: Backlog -> Doing. Criteria at claim: 60762cc7 0aa9d349 92a47585.
- 2026-12-11: Doing -> Done. Row 1.8.3.13-1 now names the test that carries it and asserts the ack delivery tag; matrix test and full Extended suite pass.
