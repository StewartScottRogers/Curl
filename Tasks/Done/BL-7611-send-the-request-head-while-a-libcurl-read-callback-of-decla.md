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
completed: 2026-12-29
---
# BL-7611 — Send the request head while a libcurl read callback of declared length is paused

## Goal

An HTTP/1.1 upload through libcurl sends its request head when the read callback pauses before the first byte, as curl 8.24.0 does, whether or not `CURLOPT_INFILESIZE` is set.

## Context

Found by the shift-end review of 2026-12-29 by reading the code; not reproduced yet. BL-7602 caused it, so `v0.4.0-preview.34` does not have it and `v1.0.0` (`819c82597f`) does.

`HttpRequestFraming.OfUpload` takes an upload as "at hand" when `upload.CanSeek && upload is not IRewindableUpload`. `CallbackReadStream` can seek once `DeclaredLength` is set and is not an `IRewindableUpload`. So `HttpRequestBodyWriter.BlocksBeforeHead` is true and the read goes through `ReadWithoutRacingResponse`, which neither sends the held head nor watches for the response. When the callback returns `CURL_READFUNC_PAUSE`, the head waits for the unpause. An application that unpauses only after the server has reacted waits for ever.

## Acceptance criteria

- [x] The fault is reproduced first with a failing test through the engine: a paused read callback with a declared length, a server that must see the head before the unpause.
- [x] curl 8.24.0's libcurl is measured for the same case, with and without `CURLOPT_INFILESIZE`, and Curl sends the head at the same point.
- [x] A stream counts as at hand only when it says so or is a file on disk; every production stream that reaches `OfUpload` and `StreamBody` is listed in Notes with its answer, mime callback parts included.
- [x] An early answer (401, 413) that arrives while the callback is paused is seen, as before BL-7602.
- [x] The BL-7602 cases still match, and unit tests pin both.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Reproduced (2026-12-29) by `PerformAsync_UploadPausedBeforeItsFirstByte_SendsTheHeadAndSeesTheEarlyAnswer`: with
`CURLOPT_INFILESIZE` the transfer timed out. libcurl 8.24.0 (static build, Linux) against an early `401` sends the head,
`Content-Length: 3` with the size and `Transfer-Encoding: chunked` + `Expect: 100-continue` without, and finishes with
result 0; a Libcurl program now sends the same bytes and gets the same answer for both.

Production streams that reach `OfUpload`: a `-T` `FileStream` (at hand); `UploadSizedBeforeTraceStream` (says so when it
wraps a file, `IContentAtHandSource`); `RateLimitedUploadStream`, `StandardInputUploadStream`,
`RewindableStandardInputUploadStream`, `CallbackReadStream`, `SeekingCallbackReadStream`,
`IoctlRewoundCallbackReadStream`, `MimeCallbackReadStream`, `ReadCountingStream`, `RewindableReadCountingStream` and
`WindowsTextModeReadStream` (not). `StreamBody`: the form builder's body is at hand unless a part, however deep, is
standard input, a pipe or a `curl_mime_data_cb` callback (encoded sub-parts lost that mark, fixed here); the CRLF
wrapper keeps the mark; every other `StreamBody` leaves it off. A Curl.Api or libcurl upload of declared length from
a callback over local data now sends its head alone if the callback pauses, as libcurl does.

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: b2d92126 442585a9 ea9b7a9b 0f0fab1d c8b7598d c271975f efc6e1b7.
- 2026-12-29: Doing -> Done. CI run 52619906023 passed
