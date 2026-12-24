---
id: BL-7324
title: Run the other extended conformance cases on a clock that does not move
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Conformance/Extended/Curl.Conformance.Extended.UnitTests]
requirement: none
created: 2026-12-24
completed:
---
# BL-7324 — Run the other extended conformance cases on a clock that does not move

## Goal

No case of `Curl.Conformance.Extended.UnitTests` fails because the computer is busy.

## Context

BL-7267 showed the cause for WebTransport: the cases ran `curl -m 10` on the real clock, so a server stalled for 11 s ended them
with exit 28 (measured on 2026-12-24). `WebTransportRun` now uses `TimerJumpingClock` without `-m`.

Only read: other cases still pass `-m 10` or the like on the real clock, among them `XmppRun`, `StompRun`, `RedisCaseRun`, `NatsRun`,
`DnsOverQuicCases` and the AMQP, Kafka and gRPC cases. No failure of theirs is known.

## Acceptance criteria

- [ ] Every case that is not about a time limit runs on a clock that does not move, or Notes says why it cannot.
- [ ] One case of each changed run helper passes with its server stalled for longer than the old limit; the stall is not committed.
- [ ] A run that never ends still stops, with a message that names the case.
- [ ] What each case asserts is unchanged, and cases about time limits still prove them.
- [ ] `dotnet test Conformance/Extended/Curl.Conformance.Extended.UnitTests --filter "TestCategory!=Integration"` passes on Windows and Linux.

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 61599ecc a7cbe69d 243a5607 32da7c5a 08b61737.
