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
completed:
---
# BL-6177 — Wake an HTTP/2 upload when another stream read its WINDOW_UPDATE before it began to wait

## Goal

An HTTP/2 upload that finds its send window used up always wakes once the WINDOW_UPDATE that reopens it has been read, whichever stream read it.

## Context

Found by reading the code in BL-6170, which closed the same gap for a stream's own frames and for the wait for a free stream place; not yet reproduced. `Http2StreamConnection` sends DATA through `Http2Session.WriteDataAsync`; when that sends nothing because a window is used up, it reads through `Http2Session.ReceiveAsync`. A WINDOW_UPDATE is not queued in the stream's inbox, so when another `-Z` stream reads it between the refused write and the wait, the wait begins a read of the connection that may never complete if the server is itself waiting for the data.

## Acceptance criteria

- [ ] A test in `Curl.Original.Protocol.Http.UnitTests` has another stream read the WINDOW_UPDATE between a stream's refused DATA write and its wait, the server sending nothing more, and the upload completes.
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: a9dbe92f 3d836d5e.
