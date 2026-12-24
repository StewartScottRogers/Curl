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
completed: 2026-12-24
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

- [x] Every case that is not about a time limit runs on a clock that does not move, or Notes says why it cannot.
- [x] One case of each changed run helper passes with its server stalled for longer than the old limit; the stall is not committed.
- [x] A run that never ends still stops, with a message that names the case.
- [x] What each case asserts is unchanged, and cases about time limits still prove them.
- [x] `dotnet test Conformance/Extended/Curl.Conformance.Extended.UnitTests --filter "TestCategory!=Integration"` passes on Windows and Linux.

## Notes

- `UnmovingClockRun` (test project, `Harness/`) runs a case on `UnmovingClock`, which reads one instant and fires no timer. 64 files use it in
  place of `ExtendedConformanceHarness`, and their `-m 3`, `-m 10`, `-m 30` and `-m 60` are gone. `DnsReferenceRun` moved to the test project for it.
- A run that never ends stops after 5 minutes of real time with "<test>: "curl <arguments>" had not ended after 00:05:00."; a test pins the text.
- Cases about a time limit keep their `-m` and exit 28: `TimerJumpingRun` moves the clock once curl waits in vain (`-m 1` of mqtt5, amqp1 and redis).
- Cases about one of curl's own waits use `SelectedWaitClock`, which ends only waits of that length: the Kafka leader retry (250 ms), the MCP
  server's grace period (5 s), the AMQP 1.0 idle-time-out (500 ms) and the MQTT 5 keep-alive.
- One assertion is stricter: the AMQP 1.0 idle case now sees exactly the five empty frames of 2500 ms, where real time only allowed "at least one".
  `GrpcRequestHeaderCases` keeps one `-m 10`, because the case is about where the `grpc-timeout` header it makes stands.
- Still on real time: `Subscribe_ServerKeepAlive_PingsAgainEachInterval...` gives curl 2 s to read a PINGRESP before the next interval passes.
  Nothing outside curl shows that read. The other real waits are in servers (`Credit_ContainerGrantsNoneFor300ms`) and limit nothing.
- Stall proof on 2026-12-24, not committed: every TCP and TLS server held back 11 s, the first datagram 11 s, the MCP stdio server 31 s; 211 cases, at least
  one of each changed helper, 198 passed. The 13 others do not use a changed helper: 12 CoAP cases on `TimerJumpingClock`, which needs a datagram's
  answer delivered at once, as the harness does and the stall did not, and `ReferenceRunTests.EndAsync_...`, about the harness's own 5 s limit.
- Windows: 1753 passed, 1 skipped. Linux (`dotnet/sdk:10.0` container): 1752 passed, 2 skipped.

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 61599ecc a7cbe69d 243a5607 32da7c5a 08b61737.
- 2026-12-24: Doing -> Done. CI run 51624847083 passed
