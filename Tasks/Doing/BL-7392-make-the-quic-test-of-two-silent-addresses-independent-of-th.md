---
id: BL-7392
title: Make the QUIC test of two silent addresses independent of the computer's speed
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitTests/TcpConnectorQuicTests.AddressRace.cs]
requirement: none
created: 2026-12-25
completed:
---
# BL-7392 — Make the QUIC test of two silent addresses independent of the computer's speed

## Goal

`ConnectMultiplexedAsync_WhenBothAddressesAreSilent_EachTimesOutAndFailedToConnectIsWrittenOnce` gives the same answer on every run.

## Context

It failed once for session lane 4 on 2026-12-25, in a Linux container on a busy computer, beside BL-7332: `Assertion failed. Expected values to be equal. expected: 2, actual: 1`, at `Assert.AreEqual(2, events.Info.Count(line => line.EndsWith("ERR_HANDSHAKE_TIMEOUT", ...)))`. That run had the library without BL-7332, which changes the closing line only; the test passed in every other run. Its helper `AdvanceUntilDoneAsync` moves the manual clock 50 ms after each real `Task.Delay(1)`, so how far the clock gets before an address is dialled depends on the computer; that this is the cause is a guess.

## Acceptance criteria

- [ ] The cause is found and named in Notes.
- [ ] The test advances the clock only when the dial waits on it, and passes 200 times in a row on a busy computer.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-25: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: 8698620c 514d1ac0 c271975f.
