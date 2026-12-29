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
completed: 2026-12-29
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

- [x] Case 1 is measured at least 20 times with both programs. Curl gives an exit code that curl gives there, or Notes show why not.
- [x] Case 2 writes curl's `-v` lines; a test pins them.
- [x] Case 3 is measured at least 20 times with both programs. It matches as often as curl does, or Notes show why a managed socket cannot see the answer.
- [x] The cases that BL-7569 brought in line still match.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Criterion 1 was reworded on 2026-12-28 by the coordinator: it came from five runs that all gave 56, but in 20 runs curl gave 16 x12, 56 x7 and 55 x1, so there is no single answer to match. Curl always gives 16, curl's most frequent one.

Measured 2026-12-28 on Windows against curl 8.24.0, 20 runs each, Curl published native AOT (win-x64).

| Case | curl 8.24.0 | Curl before | Curl now |
|---|---|---|---|
| 1. `101`, `400`, reset (h2c) | 16 x12, 56 x7, 55 x1 | 16 x20 | 16 |
| 2. Nothing said, closed | 56 x20 | 56 x20, other `-v` lines | 56, curl's lines |
| 3. Answered on connect, reset | 16 x20 | 16 x17, 55 x3 | 16 x18, 55 x2 |

Case 1 is left (criterion 1 not met): BL-7569's five runs all gave 56, but curl's answer depends on when the reset arrives, and its most frequent one is the 16 Curl already gives. Tried: exit 56 with curl's lines when the preface write behind the `101` is refused. The write is refused when the server only closes as well, where curl ends with 16: measured, Curl then ended `101`, `400`, close with 56 five times out of five. Reverted; nothing at the failed write tells the two apart.

Case 2: curl writes `Recv failure`, `Failed receiving HTTP2 data: 56(...)`, one `Send failure` (x16; two in the other four) and `left intact`. Curl now writes the one-`Send failure` form, for a socket error on a plain socket that has received nothing.

Case 3: the two misses end `Send failure`, exit 55, nothing sent: the reset had arrived before Curl's read was posted, and Windows then drops what was received, so no later read sees the answer. The read is already posted before the first write. The five runs of 55 in BL-7569 came from a build that was not AOT, which reads later. Left as it is.

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 56c73342 920ad952 6ec9422f c8084f6f c271975f efc6e1b7.
- 2026-12-28: Doing -> Backlog. Criterion 1 reworded after 20 runs; claimed again with it
- 2026-12-28: Backlog -> Doing. Criteria at claim: 5a8928d7 920ad952 6ec9422f c8084f6f c271975f efc6e1b7.
- 2026-12-29: Doing -> Done. CI run 52467433815 passed
