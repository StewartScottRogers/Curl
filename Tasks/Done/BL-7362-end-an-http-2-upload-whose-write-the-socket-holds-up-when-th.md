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
completed: 2026-12-25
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

- [x] Curl ends as curl 8.24.0 does, with its exit code and body, in each row above, over cleartext and over TLS.
- [x] HTTP/3 is measured or read for the same fault, and a task is filed if it has it.
- [x] A focused unit test in the changed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482) and is platform-neutral.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Done by session lane 6 on 2026-12-24; the reasons are in ADR-1950.

- Cause: the session held its frame lock while the socket took DATA, and reading a frame needs that lock. Writes are now put in line under it and waited for without it, and an upload waits for its DATA and for the next frame at once.
- Measured with the official curl 8.24.0 on Windows and `i81b4u/byo-curl:8.24.0-2026121601` on Linux, against a server on the same computer: 37 cases (what the server sends, cleartext, TLS 1.2 and 1.3, 1 GB and default windows) and the same with an interim 100 first, with `-H Expect:`, without any option and on Linux also with `Expect: 100-continue`. The rows above match in exit code and body. So do the 100-first ones, lane 3's 413 and close after a 100 among them (exit 0 with the body, exit 16), and each has a unit test. All were measured again after the last change to the code and the rebase onto BL-7361.
- Still different, on purpose: after a 200 that ends the stream curl waits for `-m` (exit 28) and Curl ends with exit 0. On Windows curl also hangs after a malformed frame, where Curl gives curl's Linux answer, exit 16.
- Still different: a 413 with a body but no END_STREAM ends with exit 28 in both, but only curl has written the body. A TCP reset on Linux is exit 16, or 56 with another text over TLS: BL-7381.
- An interim 100 is still written only with the final response, as before this change: BL-7383. The final response, reset or close behind it is not held back.
- The Linux tests found a second fault, fixed here: a read that failed just as its last waiter gave up lost its failure, and the next read waited for ever.
- HTTP/3 was read, not measured, and has the same fault: BL-7382.
- Checks: Http tests, 3536 passed on Windows and 3554 on Linux, there six times over; Console 4023 and Libcurl 1619 on Windows; Conformance 4713 on Windows. Curl.Original.Protocol.Http.UnitLibrary has 100% line and branch coverage and no failing member.
- Upstream case 594 failed once in the Conformance run under a test limit of 15 s that this session had set itself, while the computer was at full load; it is a case judged by real time (BL-7368). Without that limit the whole run passed.

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 06206087 210a5e89 47f88e4b c271975f.
- 2026-12-25: Doing -> Done. CI run 51748380252 passed
