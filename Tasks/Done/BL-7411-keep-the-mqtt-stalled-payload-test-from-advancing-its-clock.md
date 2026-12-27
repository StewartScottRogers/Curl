---
id: BL-7411
title: Keep the MQTT stalled-payload test from advancing its clock twice
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Mqtt/Curl.Original.Protocol.Mqtt.UnitTests/MqttProtocolHandlerTransferEventsTests.cs]
requirement: none
created: 2026-12-26
completed: 2026-12-26
---
# BL-7411 — Keep the MQTT stalled-payload test from advancing its clock twice

## Goal

`ExecuteAsync_PublishPayloadStalledForASecond_ReportsTheRunThatFoundNothing` gives the same result however slow the machine is.

## Context

It failed once, on Linux, in CI run 52049946516 (commit c6d1175632, which changes only Curl.Networking and documents): `CollectionAssert.AreEqual failed. Different number of elements`, at line 214. Read in the code, not reproduced: the test advances its manual clock by a second in a loop until the transfer has ended. Once the first `EEEE AAAAGAIN` line has released the held read, the loop can advance the clock again before the transfer has gone on, which writes the state line and `EEEE AAAAGAIN` a second time. The product code is not suspected.

## Acceptance criteria

- [x] The extra lines are reproduced with the old test, for example by delaying the transfer after the release, or the Notes say why not and what else explains the failure.
- [x] The test advances the clock only as far as the case needs, and passes 500 runs in a row under load.
- [x] It still fails if the line is not written after a second, or is written before.
- [x] Other tests that advance a manual clock in a loop until a transfer ends are checked for the same race; any that has it is fixed here or has a task.
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

- Fixed in 09b48ec348 (test only). The test now asserts that the handler's next timer is due at one second, advances 999 ms, checks nothing was written, advances the last millisecond and awaits the transfer. An interval other than a second fails the timer assertion, a line written early fails the check, and a line never written fails the transcript comparison (by reading; not run against a changed product).
- Reproduced with the old test on Windows by releasing the held read 100 ms late: `CollectionAssert.AreEqual failed. Different number of elements`.
- After the fix: 500 runs in a row in one test host on a machine loaded by seven lanes, passed; the MQTT unit tests 202 passed, 5 skipped; build with `-warnaserror` and the format check clean. Only the MQTT test project was built and run.
- Other tests that move a manual clock in a loop until something completes, read on 2026-12-26 (searched by `IsCompleted` beside an `Advance` call): none asserts output counted per timer tick, so none has this failure. The nearest is `TcpConnectorQuicTests.AddressRace`, whose 50 ms steps would have to run 180 times after its 1 s limit before the 10 s handshake timer changed the answer.

## Log

- 2026-12-26: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: b295beb2 e4438a68 05663de7 99412523 5b435bc9.
- 2026-12-26: Doing -> Done. CI run 52055358676 passed
