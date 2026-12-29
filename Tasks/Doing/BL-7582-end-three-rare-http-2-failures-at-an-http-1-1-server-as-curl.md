---
id: BL-7582
title: End three rare HTTP/2 failures at an HTTP/1.1 server as curl does
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests]
requirement: none
created: 2026-12-28
completed:
---
# BL-7582 — End three rare HTTP/2 failures at an HTTP/1.1 server as curl does

## Goal

The three cases that BL-7569 measured and left end with curl 8.24.0's exit code, error text and `-v` lines.

## Context

Measured in BL-7569 against curl 8.24.0, five runs each, at a server that speaks only HTTP/1.1:

1. `--http2` over plain HTTP: the server sends `101`, then a `400` answer, then resets. curl exits 56, Curl 16.
2. The server says nothing and closes: the same exit code and error, but curl writes more `-v` lines.
3. The server answers on connect and resets at once: curl exits 16, Curl 55. The reset drops the unread answer, so this may be a race that curl wins.

## Acceptance criteria

- [ ] Case 1 gives curl's exit code, error text and `-v` lines; a test with a fake connection pins it.
- [ ] Case 2 writes curl's `-v` lines; a test pins them.
- [ ] Case 3 is measured at least 20 times with both programs. It matches as often as curl does, or Notes show why a managed socket cannot see the answer.
- [ ] The cases that BL-7569 brought in line still match.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 56c73342 920ad952 6ec9422f c8084f6f c271975f efc6e1b7.
