---
id: BL-7065
title: Turn a write that races an RST_STREAM on a shared HTTP/2 connection into a transfer failure
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Wire/Http2/Curl.Http2.UnitLibrary/Http2Connection.cs]
requirement: none
created: 2026-12-22
completed:
---
# BL-7065 — Turn a write that races an RST_STREAM on a shared HTTP/2 connection into a transfer failure

## Goal

Writing to a stream that another stream's read has just seen reset ends that transfer with curl's exit code, never with an unhandled `InvalidOperationException`.

## Context

Found by reading the code while fixing BL-6978, which closed the same race for GOAWAY. With `-Z`, one stream's read can process an RST_STREAM for a stream whose upload is about to write. Not reproduced: write the failing test first.

## Acceptance criteria

- [ ] A deterministic test resets a stream between its writes and gets a transfer result with curl's exit code, not an exception.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 88b08cf6 c271975f efc6e1b7.
