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
completed:
---
# BL-7411 — Keep the MQTT stalled-payload test from advancing its clock twice

## Goal

`ExecuteAsync_PublishPayloadStalledForASecond_ReportsTheRunThatFoundNothing` gives the same result however slow the machine is.

## Context

It failed once, on Linux, in CI run 52049946516 (commit c6d1175632, which changes only Curl.Networking and documents): `CollectionAssert.AreEqual failed. Different number of elements`, at line 214. Read in the code, not reproduced: the test advances its manual clock by a second in a loop until the transfer has ended. Once the first `EEEE AAAAGAIN` line has released the held read, the loop can advance the clock again before the transfer has gone on, which writes the state line and `EEEE AAAAGAIN` a second time. The product code is not suspected.

## Acceptance criteria

- [ ] The extra lines are reproduced with the old test, for example by delaying the transfer after the release, or the Notes say why not and what else explains the failure.
- [ ] The test advances the clock only as far as the case needs, and passes 500 runs in a row under load.
- [ ] It still fails if the line is not written after a second, or is written before.
- [ ] Other tests that advance a manual clock in a loop until a transfer ends are checked for the same race; any that has it is fixed here or has a task.
- [ ] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

## Log

- 2026-12-26: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: b295beb2 e4438a68 05663de7 99412523 5b435bc9.
