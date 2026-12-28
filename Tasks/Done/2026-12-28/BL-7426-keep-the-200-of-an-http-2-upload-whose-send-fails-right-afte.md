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
completed: 2026-12-27
---
# BL-7426 — Keep the 200 of an HTTP/2 upload whose send fails right after it

## Goal

The test `ExecuteAsync_ASendFailsAfterA200WhileTheBodyWaitedForWindow_DeliversTheResponseThenFailsWith55` gives the same result on every run, and a `200` that arrived before the send failed is always reported.

## Context

CI run 52071994868 failed on Linux on 2026-12-27 at 05ad8819c4: response code expected 200, actual 0. The run before it passed, and neither the test nor the HTTP/2 code changed in between; `HttpTransferDeadline.cs` (BL-7422) did, so rule that out. The test came with BL-7384 (96d3fc5413). Not known yet: whether only the test races, or Curl can lose a response head that was already received when a send fails.

## Acceptance criteria

- [x] The Notes name the cause, and say whether the test or the product was at fault, with the evidence.
- [x] If the product can lose a received head, it is fixed, and a deterministic test that fails without the fix pins it.
- [x] The test passes 500 runs in a row with the processor busy, and still checks what its name says.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

The product was at fault. `HttpContinueWaitConnection.AnsweredWithFinal2xx` was true only once the wait's own read of
the status line had completed. The HTTP/2 body write takes frames itself while it waits for window, so it can take the
`200`'s HEADERS, then the window, fail its next write and throw before that read's continuation has run; the failure
then escaped and the `200` was lost (response code 0). `HttpTransferDeadline.cs` (BL-7422) is not on this path: ruled
out. Evidence: the failing test, unchanged, failed 1 of 1920 runs here (32 at once) before the fix and 0 of 1920 after
(640 each at 1, 32 and 128 at once, processor busy); `HttpContinueWaitFinal2xxTests`, which takes the head through the
body write with no status line read at all, fails for `200` without the fix. The fix: a final 2xx the stream has
received answers at once (`Http2StreamConnection.HasReceivedFinal2xx`, agreed with lane 2). HTTP/3 has its own stream
type and was not examined. Gates: `Curl.Original.Protocol.Http.UnitLibrary` 100/100, 0 failing members.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 76cc8ee2 f050b89b e7133911 c271975f.
- 2026-12-27: Doing -> Done. CI run 52081259614 passed
