---
id: BL-7390
title: Keep the QUIC address race test from ending both attempts before the race waits for them
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitTests/QuicAddressRaceTests.cs]
requirement: none
created: 2026-12-25
completed: 2026-12-26
---
# BL-7390 — Keep the QUIC address race test from ending both attempts before the race waits for them

## Goal

`QuicAddressRaceTests.RunAsync_AFailureWhileAnotherRuns_WaitsForTheOther` passes however the threads run.

## Context

Seen by session lane 6 on 2026-12-25 on Linux in the full check of BL-7357, once: `Assert.AreEqual(CurlExitCode.SendError, result.ExitCode)`, expected `SendError`; the filtered log did not keep the actual value.

Read in the code, not reproduced: the test ends attempt 1 and then attempt 0 as soon as it sees two attempts in its list. The list is filled inside the callback, so the race may not be waiting yet, and `FirstToEndTheRaceAsync` then takes the ended attempts in the order they were started: attempt 0 first, and attempt 1, `SslPinnedPubKeyNotMatch`, as the last failure. The test came with BL-7298; BL-7357 changed neither it nor the code it runs.

## Acceptance criteria

- [x] The test passes also when the race has not begun to wait when the first result is set.
- [x] The other tests in the class are read for the same fault.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Reproduced before the fix in a throwaway stress harness: 326 failures of 4016 runs, expected `SendError`, actual
`SslPinnedPubKeyNotMatch`. The test now waits for each dial through a semaphore, and ends attempt 0 before attempt 1,
checking the race still runs in between, so it holds whether or not the race has begun to wait. After the fix: 0
failures of 4016, one at a time and 32 at once, with the processor at 100%. The class's other tests had only the same
early read of the attempts list, which the semaphore removes.

## Log

- 2026-12-25: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: 904fedd8 e650cb02 c271975f.
- 2026-12-26: Doing -> Done. CI run 52054087591 passed
