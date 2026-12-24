---
id: BL-7236
title: Word a failed HTTP/2 connection as curl does for each -Z transfer on it
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2Session.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpTransferMessages.cs]
requirement: none
created: 2026-12-23
completed:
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

- [ ] Notes hold curl 8.24.0's messages for five `-Z` transfers on a connection failed this way, over TLS and h2c, and Curl gives the same texts to the same roles.
- [ ] A focused unit test in the library's own `.UnitTests` project pins each corrected behaviour (ADR-0482) and is platform-neutral.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 18c47f0b 76295156 c271975f efc6e1b7.
