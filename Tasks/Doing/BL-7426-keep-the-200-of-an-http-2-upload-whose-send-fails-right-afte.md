---
id: BL-7426
title: Keep the 200 of an HTTP/2 upload whose send fails right after it
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/Http2ContinueWaitStatusTests.cs]
requirement: none
created: 2026-12-27
completed:
---
# BL-7426 — Keep the 200 of an HTTP/2 upload whose send fails right after it

## Goal

The test `ExecuteAsync_ASendFailsAfterA200WhileTheBodyWaitedForWindow_DeliversTheResponseThenFailsWith55` gives the same result on every run, and a `200` that arrived before the send failed is always reported.

## Context

CI run 52071994868 failed on Linux on 2026-12-27 at 05ad8819c4: response code expected 200, actual 0. The run before it passed, and neither the test nor the HTTP/2 code changed in between; `HttpTransferDeadline.cs` (BL-7422) did, so rule that out. The test came with BL-7384 (96d3fc5413). Not known yet: whether only the test races, or Curl can lose a response head that was already received when a send fails.

## Acceptance criteria

- [ ] The Notes name the cause, and say whether the test or the product was at fault, with the evidence.
- [ ] If the product can lose a received head, it is fixed, and a deterministic test that fails without the fix pins it.
- [ ] The test passes 500 runs in a row with the processor busy, and still checks what its name says.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 76cc8ee2 f050b89b e7133911 c271975f.
