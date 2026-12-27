---
id: BL-7391
title: Keep a pushed frame piece from completing the read before the test waits for it
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/ReadAheadConnectionStreamTests.cs]
requirement: none
created: 2026-12-25
completed:
---
# BL-7391 — Keep a pushed frame piece from completing the read before the test waits for it

## Goal

`ReadAheadConnectionStreamTests.ReadTowardsNextFrameAsync_AFrameInPieces_KeepsEveryByteAcrossACancelledWait` passes however busy the computer is.

## Context

Seen by session lane 6 on 2026-12-25 on Windows in the full check of BL-7362, once in about 20 runs: `Test 'ReadTowardsNextFrameAsync_AFrameInPieces_KeepsEveryByteAcrossACancelledWait' timed out after 15000ms`. The runs before it and both Linux runs after it passed.

`ReadTowardsNextFrameAsync` waits for one read of the connection. The test pushes 7 bytes to a read already pending and then calls it. When the thread pool has put those bytes in the buffer first, the call starts another read, which waits for bytes the test pushes only afterwards, so it never ends. The test is older than BL-7362 and that task did not change it or the code it runs. With a pause of 300 ms after that push, which puts the bytes in the buffer first, the test times out on the code from before BL-7362 too.

## Acceptance criteria

- [ ] The test passes when the pushed bytes are buffered before the next call and when they are not.
- [ ] The other tests in the class that push to a pending read are read for the same fault.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-25: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: bfdbe07f c2b41675 c271975f.
