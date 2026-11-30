---
id: BL-6177
title: Wake an HTTP/2 upload when another stream read its WINDOW_UPDATE before it began to wait
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Original.Protocol.Http.UnitLibrary/Http2Session.cs, Curl.Original.Protocol.Http.UnitLibrary/Http2StreamConnection.cs, Curl.Original.Protocol.Http.UnitTests/Http2SessionWindowWaitTests.cs]
requirement: none
created: 2026-11-29
completed: 2026-11-29
---
# BL-6177 — Wake an HTTP/2 upload when another stream read its WINDOW_UPDATE before it began to wait

## Goal

An HTTP/2 upload that finds its send window used up always wakes once the WINDOW_UPDATE that reopens it has been read, whichever stream read it.

## Context

Found by reading the code in BL-6170, which closed the same gap for a stream's own frames and for the wait for a free stream place; not yet reproduced. `Http2StreamConnection` sends DATA through `Http2Session.WriteDataAsync`; when that sends nothing because a window is used up, it reads through `Http2Session.ReceiveAsync`. A WINDOW_UPDATE is not queued in the stream's inbox, so when another `-Z` stream reads it between the refused write and the wait, the wait begins a read of the connection that may never complete if the server is itself waiting for the data.

## Acceptance criteria

- [x] A test in `Curl.Original.Protocol.Http.UnitTests` has another stream read the WINDOW_UPDATE between a stream's refused DATA write and its wait, the server sending nothing more, and the upload completes.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- Reproduced: `Http2SessionWindowWaitTests` times out without the fix and passes with it.
- Fix: a refused body write (`Http2Session.WriteBodyDataAsync`) records, under the frame lock, how many frames had been read;
  `Http2Session.ReceiveAsync` starts no read for that stream once the count has moved, so the write is tried again.
  A count, not a query of the send window, because the frame layer throws for a stream a late reset closed.
  The same record covers DATA withheld after a status of 300 or above, and a concurrent response read on the same stream.
- Build clean, fast tests green, format clean, Measure-CodeQuality for the HTTP library: 0 failing members.

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: a9dbe92f 3d836d5e.
- 2026-11-29: Doing -> Done. An HTTP/2 upload wakes once its window has been reopened, whichever stream read the WINDOW_UPDATE.
