---
id: BL-7065
title: Turn a write that races an RST_STREAM on a shared HTTP/2 connection into a transfer failure
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Wire/Http2/Curl.Http2.UnitLibrary/Http2Connection.cs, Wire/Http2/Curl.Http2.UnitTests/Http2ConnectionTests.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2StreamConnection.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/Http2WriteAfterResetTests.cs]
requirement: none
created: 2026-12-22
completed: 2026-12-22
---
# BL-7065 — Turn a write that races an RST_STREAM on a shared HTTP/2 connection into a transfer failure

## Goal

Writing to a stream that another stream's read has just seen reset ends that transfer with curl's exit code, never with an unhandled `InvalidOperationException`.

## Context

Found by reading the code while fixing BL-6978, which closed the same race for GOAWAY. With `-Z`, one stream's read can process an RST_STREAM for a stream whose upload is about to write. Not reproduced: write the failing test first.

## Acceptance criteria

- [x] A deterministic test resets a stream between its writes and gets a transfer result with curl's exit code, not an exception.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- 2026-12-22 (lane 4): done, commit `fix(http2): BL-7065`. Reproduced: `InvalidOperationException: HTTP/2 stream 1 is not open.`. `Http2Connection` now throws the peer's `Http2StreamResetException` for a write to a stream it reset; `Http2StreamConnection` stops sending and leaves the failure to the next read (exit 92), which keeps a response that came before the reset. Http2, Http, Console and Conformance unit tests passed; gates 0 failing members. Not measured against curl: the race cannot be timed with it.

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 88b08cf6 c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51243180663 passed on Windows, Linux and quality; macOS tests are skipped
