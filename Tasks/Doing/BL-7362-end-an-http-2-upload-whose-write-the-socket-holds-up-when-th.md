---
id: BL-7362
title: End an HTTP/2 upload whose write the socket holds up when the server answers or closes
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2StreamConnection.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2Session.cs]
requirement: none
created: 2026-12-24
completed:
---
# BL-7362 — End an HTTP/2 upload whose write the socket holds up when the server answers or closes

## Goal

An HTTP/2 upload whose bytes the socket will not take ends as curl 8.24.0's does when the server answers, resets the stream or closes, instead of waiting for `-m`.

## Context

The HTTP/2 counterpart of BL-7361. Measured by session lane 3 on 2026-12-24 on Linux against a cleartext server on the same computer that opens both flow-control windows to 1 GB, stops reading and answers a second later:
`curl -sS -m 10 --http2-prior-knowledge -H Expect: -T <64 MB file> http://127.0.0.1:<port>/`. curl 8.24.0 is `i81b4u/byo-curl:8.24.0-2026121601`; `--data-binary @file` and `-T -` gave curl's same answers.

| The server sends | curl 8.24.0 | Curl |
| --- | --- | --- |
| a 413 that ends the stream | exit 0 with its body in 1 s | exit 28 when `-m` ends it, no body |
| RST_STREAM, INTERNAL_ERROR | exit 92 in 1 s | exit 28 |
| a close, with nothing sent | exit 16 in 1 s | exit 28 |

Without `-m` Curl waits for as long as the server keeps the connection open. With the default 64 KB windows, where flow control and not the socket holds the body, Curl gives curl's exit code for the same three.
One difference remains there: after a 413 with a body but no END_STREAM, both end with exit 28, and only curl has written the body by then.

Not to copy: after a 200 that ends the stream while the window is used up, curl 8.24.0 waits until `-m` (exit 28); Curl ends at once with exit 0.

## Acceptance criteria

- [ ] Curl ends as curl 8.24.0 does, with its exit code and body, in each row above, over cleartext and over TLS.
- [ ] HTTP/3 is measured or read for the same fault, and a task is filed if it has it.
- [ ] A focused unit test in the changed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482) and is platform-neutral.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 06206087 210a5e89 47f88e4b c271975f.
