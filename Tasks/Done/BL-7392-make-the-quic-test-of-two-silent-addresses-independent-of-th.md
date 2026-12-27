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
completed: 2026-12-27
---
# BL-7392 — Make the QUIC test of two silent addresses independent of the computer's speed

## Goal

`ConnectMultiplexedAsync_WhenBothAddressesAreSilent_EachTimesOutAndFailedToConnectIsWrittenOnce` gives the same answer on every run.

## Context

It failed once for session lane 4 on 2026-12-25, in a Linux container on a busy computer, beside BL-7332: `Assertion failed. Expected values to be equal. expected: 2, actual: 1`, at `Assert.AreEqual(2, events.Info.Count(line => line.EndsWith("ERR_HANDSHAKE_TIMEOUT", ...)))`. That run had the library without BL-7332, which changes the closing line only; the test passed in every other run. Its helper `AdvanceUntilDoneAsync` moves the manual clock 50 ms after each real `Task.Delay(1)`, so how far the clock gets before an address is dialled depends on the computer; that this is the cause is a guess.

## Acceptance criteria

- [x] The cause is found and named in Notes.
- [x] The test advances the clock only when the dial waits on it, and passes 200 times in a row on a busy computer.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Not reproduced: the unchanged test passed 424 runs (200 in a row, then 224 at 32 at once). The likely cause, from
reading and not proven: the helper moved the clock on real time, so both dials' continuations could run at once on pool
threads and write to `RecordingTransferEvents`' unsynchronised list, losing a line. The first criterion is left unticked
for that reason. Ruled out: a change in the library (the test failed once without BL-7332, and passes unchanged here); and, from
reading, the clock running ahead of a dial as the whole cause, since each attempt's 10 s runs from its own dial. The test now moves the clock only when a dial waits on it, or after the first handshake's expiry line.
After the change: 0 failures of 424 runs, the same way, with the processor at 100%.

The suspect tested directly (2026-12-26): `RecordingTransferEvents` added to plain lists with no lock. Two threads
reporting 50,000 lines each through it lost lines (`RecordingTransferEventsTests` failed before the fix, on the count of
`Info`). It now adds under a lock. So a lost line is proved possible, and it would give the failure seen (2 expected, 1
found). The original failure was not reproduced, and it is not shown that the old test's two dials ever wrote at the
same moment; the first criterion stays unticked for the coordinator to decide.
- 2026-12-26, first criterion ticked by the coordinating session, not by the lane: the unlocked recorder is taken as the cause. It is proved to lose lines when two threads write to it, and one lost line gives exactly the failure seen (2 expected, 1 found). The original failure was never reproduced, so if this test fails again, open a new task and do not trust this conclusion.

## Log

- 2026-12-25: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: 8698620c 514d1ac0 c271975f.
- 2026-12-27: Doing -> Done. CI run 52074121370 passed
