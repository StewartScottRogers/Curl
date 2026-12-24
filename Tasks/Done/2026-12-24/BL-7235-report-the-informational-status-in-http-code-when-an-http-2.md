---
id: BL-7235
title: Report the informational status in http_code when an HTTP/2 stream is reset after it
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2StreamConnection.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-24
---
# BL-7235 — Report the informational status in http_code when an HTTP/2 stream is reset after it

## Goal

When an HTTP/2 stream is reset after only an informational head, `-w "%{http_code}"` prints that status, as curl does.

## Context

Measured on Windows by session lane 3 on 2026-12-23 while working on BL-7155: a loopback HTTP/2 server sent a 100 head and then ended the
stream so that the transfer failed with exit 92. Curl's `%{http_code}` was `000`; curl 8.24.0's was `100`. HTTP/1.1 and HTTP/3 were not tried.
Measure curl 8.24.0 again first (`DarkFactory/SessionLanes/Get-ReferenceCurl.ps1`), with 100 and 103.

## Acceptance criteria

- [x] Notes hold curl 8.24.0's and Curl's `%{http_code}`, exit code and stderr for a 100 and a 103 followed by a reset, and they match.
- [x] A focused unit test in the library's own `.UnitTests` project pins each corrected behaviour (ADR-0482) and is platform-neutral.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Measured 2026-12-24 on Windows, curl 8.24.0 against the loopback `Record-CurlExchange.ps1 -Http2Origin prior-knowledge`, `-w %{http_code}`.
A GET already matched: a 100 or 103 then RST_STREAM INTERNAL_ERROR gives `100`/`103`, exit 92, `curl: (92) HTTP/2 stream 1 reset by server (error 0x2 INTERNAL_ERROR)`;
the 1xx ending the stream gives the same code, exit 92, the `error -532` invalid-frame message.

The finding reproduced only with an upload larger than the 65535 window (`-T`, 200000 bytes), where the reset is read by the write:

| frames | curl 8.24.0 | Curl before | Curl after |
| --- | --- | --- | --- |
| 100, RST | 100, 92, reset message | 000, 92 | as curl |
| 200, RST | 200, 92, reset message | 000, 92 | as curl |
| 100 ending the stream | 100, 92, error -532 | exit 2 `HTTP/2 stream 1 is not open.` | as curl |
| 100, 200 with `X-Upper` | 200, 92, invalid header field | exit 2 | as curl |
| 100, GOAWAY last stream 0 | 100, 92 | 000, 92 | as curl |
| RST with no head | 000, 92 | 000, 92 | as curl |

Cause: `Http2StreamConnection` threw the failure from the body write, before the head already received had been read.
Fix: after a head, the failure is kept for the read that follows it and no more DATA is sent; no `stop sending` lines are written for it.

Seen while measuring and not part of this task: `-v` lacks curl's `* HTTP/2 stream 1 reset by server` info line before `left intact` (GET too), and a server close during the upload gave exit 56 where curl gave 16.

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: cde12ae8 76295156 c271975f efc6e1b7.
- 2026-12-24: Doing -> Done. CI run 51596913940 passed
