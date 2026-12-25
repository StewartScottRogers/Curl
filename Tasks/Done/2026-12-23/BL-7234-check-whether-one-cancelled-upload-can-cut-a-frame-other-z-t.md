---
id: BL-7234
title: Check whether one cancelled upload can cut a frame other -Z transfers then write behind
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2Session.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7234 — Check whether one cancelled upload can cut a frame other -Z transfers then write behind

## Goal

A transfer cancelled while it writes on a shared HTTP/2 connection cannot make another transfer's bytes land inside its unfinished frame.

## Context

Read in the code by session lane 3 on 2026-12-23 while working on BL-7156, not measured. The transfers of a `-Z` run share one connection
and one frame lock in `Http2Session.cs`. A write cancelled part way (by `--speed-limit`, for example, or a limit of one transfer) can
leave a frame cut on the wire. It sets `incoming.IsWriteCancelled`, which stops new streams, the closing GOAWAY and, since BL-7156, the
RST_STREAM. The writes of the other open streams do not appear to look at it, so their frames would be read as the rest of the cut one.

## Acceptance criteria

- [x] Notes say, from a test with a scripted peer that stops reading mid-frame, whether another stream's bytes follow the cut frame, and what curl 8.24.0 does with the other transfers.
- [x] If they do, the other transfers fail or go on as curl's do, and nothing is written behind the cut frame.
- [x] A focused unit test in the library's own `.UnitTests` project pins each corrected behaviour (ADR-0482) and is platform-neutral.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Done by session lane 3 on 2026-12-23 in 9b56d1dd24 (ADR-1824, amends ADR-1807).

- It was real. With a server that stops reading half way through a DATA frame for 5 s and two `-Z` uploads, the first with `-m 2`, the published
  `preview` binary on Linux sent a broken frame in 2 of 7 runs, and the second upload then failed with exit 28 after its own 20 s. On Windows the
  frame was whole (1 run), but the ended stream got no RST_STREAM.
- curl 8.24.0 keeps what the socket did not take in the connection's send queue: the frame goes out whole, RST_STREAM (STREAM_CLOSED) follows, the other upload gets its 200.
- Fix: a cancelled transfer gives up its wait, not the write (`ReadAheadConnectionStream`); the reset queues behind it; windows are charged before the write.
- Found on the way and fixed: a transfer cancelled while it acknowledged a frame lost another stream's DATA.
- End to end with the built curl: Linux 17 of 17 runs clean, Windows 2 of 2, the second upload 200 each time.
- The new tests were not run against the old code; the old binary's runs above are the proof that it failed.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 3d21b97f d1d849df 76295156 c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51497353494 passed
