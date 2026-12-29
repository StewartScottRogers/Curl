---
id: BL-7611
title: Send the request head while a libcurl read callback of declared length is paused
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpRequestFraming.cs, Transfer/Engine/Curl.Engine.UnitLibrary/CallbackReadStream.cs]
requirement: none
created: 2026-12-29
completed:
---
# BL-7611 — Send the request head while a libcurl read callback of declared length is paused

## Goal

An HTTP/1.1 upload through libcurl sends its request head when the read callback pauses before the first byte, as curl 8.24.0 does, whether or not `CURLOPT_INFILESIZE` is set.

## Context

Found by the shift-end review of 2026-12-29 by reading the code; not reproduced yet. BL-7602 caused it, so `v0.4.0-preview.34` does not have it and `v1.0.0` (`819c82597f`) does.

`HttpRequestFraming.OfUpload` takes an upload as "at hand" when `upload.CanSeek && upload is not IRewindableUpload`. `CallbackReadStream` can seek once `DeclaredLength` is set and is not an `IRewindableUpload`. So `HttpRequestBodyWriter.BlocksBeforeHead` is true and the read goes through `ReadWithoutRacingResponse`, which neither sends the held head nor watches for the response. When the callback returns `CURL_READFUNC_PAUSE`, the head waits for the unpause. An application that unpauses only after the server has reacted waits for ever.

## Acceptance criteria

- [ ] The fault is reproduced first with a failing test through the engine: a paused read callback with a declared length, a server that must see the head before the unpause.
- [ ] curl 8.24.0's libcurl is measured for the same case, with and without `CURLOPT_INFILESIZE`, and Curl sends the head at the same point.
- [ ] A stream counts as at hand only when it says so or is a file on disk; every production stream that reaches `OfUpload` and `StreamBody` is listed in Notes with its answer, mime callback parts included.
- [ ] An early answer (401, 413) that arrives while the callback is paused is seen, as before BL-7602.
- [ ] The BL-7602 cases still match, and unit tests pin both.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: b2d92126 442585a9 ea9b7a9b 0f0fab1d c8b7598d c271975f efc6e1b7.
