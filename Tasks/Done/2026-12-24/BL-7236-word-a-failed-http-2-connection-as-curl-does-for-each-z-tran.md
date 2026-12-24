---
id: BL-7236
title: Word a failed HTTP/2 connection as curl does for each -Z transfer on it
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2Session.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpTransferMessages.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2StreamConnection.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/ReceivedFrame.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-24
---
# BL-7236 — Word a failed HTTP/2 connection as curl does for each -Z transfer on it

## Goal

When a frame fails an HTTP/2 connection that several `-Z` transfers share, each transfer's message is the one curl gives.

## Context

Measured on Windows by session lane 3 on 2026-12-23 while working on BL-7155: five uploads with `-Z` shared one connection and the server
sent DATA on stream 0. All exit 16 in both. curl 8.24.0 says `nghttp2 shuts down connection with error 1: PROTOCOL_ERROR` for one transfer
and `Error in the HTTP2 framing layer` for the others; Curl says the first for nearly all of them (582 of 584 messages).
The likely rule, not checked in curl's source: the transfer that read the frame gets the first text, the ones that find the connection
already failed get the second. Both texts are in `HttpTransferMessages.cs`.

## Acceptance criteria

- [x] Notes hold curl 8.24.0's messages for five `-Z` transfers on a connection failed this way, over TLS and h2c, and Curl gives the same texts to the same roles.
- [x] A focused unit test in the library's own `.UnitTests` project pins each corrected behaviour (ADR-0482) and is platform-neutral.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- 2026-12-24 (session lane 2). curl 8.24.0 (official Windows build), five `-T` uploads of 1000 bytes with `-Z`, frame sent after 5000 body bytes, over h2c prior knowledge and TLS (ALPN, `-k`). Transfer 0 is the first stream (1); "framing" is exit 16 `Error in the HTTP2 framing layer`, "shuts down" exit 16 `nghttp2 shuts down connection with error N`.
  - DATA on stream 0, on unopened stream 11, on stream 3 before its head: transfer 0 shuts down (error 1); 1-4 framing.
  - HPACK that does not decode: 0 shuts down (error 9: COMPRESSION_ERROR); 1-4 framing.
  - WINDOW_UPDATE 0 on stream 1, or SETTINGS on stream 1: 0 exit 92 `received invalid frame`; 1-4 framing.
  - WINDOW_UPDATE 0 on stream 5: 2 (stream 5) exit 92; 0 shuts down; 1, 3, 4 framing.
  - WINDOW_UPDATE 0 on stream 0: 0 shuts down; 1-4 framing.
  So the role is not "who read the frame": the first unfinished stream gets "shuts down", the named stream its frame's message, the rest "framing".
- Cause: `Http2Session` kept the reader's own failure as the connection's, so every stream repeated it. Fix (commit subject `fix(http): BL-7236 ...`, ADR none needed): `Http2Session.ShareOutProtocolError` and `HandShutDownToTheFirstStream` hand each stream its text through `Http2StreamConnection.TakeConnectionFailure`; other streams find the framing layer's. Flooding (nghttp2 recv error -904) is left as it was.
- Built Curl after the last code change gave the same five messages as curl for every frame above over h2c and TLS, except DATA on stream 3 before its head over TLS: Curl gives one exit 56 `schannel: server closed abruptly`, one or no "framing"/"shuts down" and the rest exit 28 after `-m`. The build before this change did the same (three runs), so it is not from this task; filed as a follow-up.
- Gate (after rebase): `Measure-CodeQuality.ps1 -Library Curl.Original.Protocol.Http.UnitLibrary` 0 failing members; Http.UnitTests 3478 passed, 44 skipped; Conformance.UnitTests 4713 passed, 1 skipped.
- Curl gives the -Z transfers their stream IDs in a varying order, so the urlnum that gets a named stream's message varies; the message follows the stream.
- Not measured: a transfer still waiting for a stream slot when an invalid frame names another stream keeps the frame's own failure.

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 18c47f0b 76295156 c271975f efc6e1b7.
- 2026-12-24: Doing -> Done. CI run 51641951798 passed
