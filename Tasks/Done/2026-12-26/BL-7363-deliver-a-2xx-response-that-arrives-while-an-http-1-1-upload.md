---
id: BL-7363
title: End an HTTP/1.1 upload held up after a 100 Continue when the server answers or closes, and deliver a 2xx that comes meanwhile
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpRequestBodyWriter.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpEarlyResponseConnection.cs]
requirement: none
created: 2026-12-24
completed: 2026-12-26
---
# BL-7363 — End an HTTP/1.1 upload held up after a 100 Continue when the server answers or closes, and deliver a 2xx that comes meanwhile

## Goal

After a `100 Continue`, a 413, a 200 or a close from a server that has stopped reading ends an HTTP/1.1 upload as it ends curl 8.24.0's, where Curl waits until `-m`. So does a 2xx response, or something that is no
response, that arrives while the upload is held up without a `100 Continue` before it.

## Context

Left over from BL-7361, which ends such an upload at a status of 300 or above, a TLS failure or the connection's end. Measured by session lane 3 on 2026-12-24 with curl 8.24.0 on Linux (`i81b4u/byo-curl:8.24.0-2026121601`) and Windows against a server
on the same computer that reads the head, stops reading and answers a second later: `curl -sS -m 10 --http1.1 -H Expect: -T <64 MB file> http://127.0.0.1:<port>/`. Curl's column was measured on Linux before BL-7361, which does not change these rows by design.

| The server sends | curl 8.24.0 | Curl |
| --- | --- | --- |
| a whole 200 with `Connection: close` | exit 0 with its body in 1 s | exit 28 when `-m` ends it, no body |
| a 200 without a length, then a close | exit 0 with its body in 1 s | exit 28, no body |
| a whole 200 that keeps the connection open, and never reads on | exit 28 at `-m`, its body written | exit 28, no body |
| the same, and reads on later | exit 0, the whole body sent | the same |
| a line that is no status line | exit 1, `Received HTTP/0.9 when not allowed`, in 1 s | exit 28 |
| a reset, with nothing sent | exit 52 on Linux, 56 `Recv failure: Connection was reset` on Windows | exit 55 `Send failure: ...` (Linux; ADR-0040) |

The same with curl's default `Expect: 100-continue`, on Linux and Windows with the same exit codes and bodies, Curl built with BL-7361:

| The server sends | curl 8.24.0 | Curl |
| --- | --- | --- |
| `100 Continue` at once, then a 413 | exit 0 with its body | exit 28, no body |
| `100 Continue` at once, then a close | exit 52 | exit 28 |
| `100 Continue` at once, then a whole 200 with `Connection: close` | exit 0 with its body | exit 28, no body |
| nothing for 2 s, then the same 200 | exit 0 with its body | exit 28, no body |
| nothing for 2 s, then a line that is no status line | exit 1 | exit 28 |

The first three are what a server that takes `100-continue` does, so they matter most.

curl reads the response while it writes the body. Curl reads the response's body only once the request body is sent, so a server that sends back what it receives and stops reading while its own writes are held up
would, read in the code and not measured, leave both waiting. A line that is no status line can still be a response under `--http0.9` or libcurl's `CURLOPT_HTTP200ALIASES`.

## Acceptance criteria

- [x] After a `100 Continue`, a 413 from a server that has stopped reading ends the upload with curl 8.24.0's exit code and body, measured on Windows and on Linux.
- [x] After a `100 Continue`, a whole 200 with `Connection: close` from such a server does the same, measured on Windows and on Linux.
- [x] After a `100 Continue`, a close by such a server does the same, measured on Windows and on Linux.
- [x] Curl gives curl 8.24.0's exit code and writes the same body in each row above, on Windows and on Linux.
- [x] A server that echoes a 64 MB upload as it reads it is measured with both, and Curl ends as curl does.
- [x] A focused unit test in the changed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482) and is platform-neutral.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Pushed as the three BL-7363 commits that end at f3433beccb; ADR-1928 is amended. While a write is held up, a response that does not stop the upload is read and delivered at once, and the upload goes on beside it.
  The two take turns (`HttpUploadTurns`, `HttpUploadDuringResponse`), so events
  still come from one of them at a time. A `100 Continue` no longer ends the search for the final status.
- Measured on 2026-12-26 with the built Curl and curl 8.24.0 against the same server, a 64 MB `-T file`, `-m 25`, plain HTTP/1.1. Linux and Windows gave the same but where the table says otherwise. curl's lines about stopping the upload are the same too, but for BL-7384's.

  | The server sends | curl 8.24.0 | Curl before | Curl now |
  | --- | --- | --- | --- |
  | `100 Continue`, then a 413 | 0 with the body | 28 | 0 with the body |
  | `100 Continue`, then a whole closing 200 | 0 with the body | 28 | 0 with the body |
  | `100 Continue`, then a close | 52 | 28 | 52 |
  | nothing for 2 s, then the closing 200, or a line that is no status line | 0 with the body, 1 | 28, 28 | 0 with the body, 1 |
  | without `Expect`: a whole closing 200, or one without a length and a close | 0 with the body | 28 | 0 with the body |
  | without `Expect`: a 200 that keeps the connection open, never reading on | 28, body written | 28, no body | 28, body written |
  | the same, reading on later | 0, all sent | 0, all sent | 0, all sent |
  | without `Expect`: a line that is no status line | 1 | 28 | 1 |
  | a reset, with or without `Expect` | 52 on Linux, 56 on Windows | 55 on Linux | 52 on Linux, 56 on Windows |
  | a 200, then a reset | 55, body written; 0 when the 200 closes | 55, no body | as curl |
  | echoes the 64 MB as it reads them | 0, all sent and received | 28, nothing received | 0, all sent and received |

- The echo was measured four ways on both platforms: without `Expect`, after a `100 Continue`, with the 200 at once and with it half a second into the wait for `100 Continue`. In the last two the body used to go out whole before any more of the
  response was read; it is now sent beside the response as well.
- 85 rows were compared on Windows and 115 on Linux, with `-T file`, `--data-binary @file` and, on Linux, `-T -`. The exit code, status and body differ in one kind of row only, a reset right after the head (BL-7384). On Windows a 413 or 200 followed at once by a reset
  is a race in which curl itself gave different exit codes over six runs each; Curl gave the response or one of curl's codes.
- Found in the last review: a body that could not be read any further left Curl waiting for the rest of a response. A file cut from 64 to 20 MB while the server held the upload up, after a 200's head, ends curl 8.24.0 and now Curl with exit 26 at once.
- Read in the code, not measured, and filed as BL-7410: with `CURLOPT_KEEP_SENDING_ON_ERROR` a resend may rewind the body while it is still being sent.
- Uploads over TLS were not measured again after the last edits. `Measure-CodeQuality.ps1` on the Http tests alone names three members outside the gates that this task did not change (`CookieHeaderFor`, `ReadHeadAsync`, a lambda in `CreateHeadReader`).
- HTTP/2 is not part of this task. Measured for BL-7362 by session lane 3 on 2026-12-24 on Linux, cleartext, `--http2-prior-knowledge` and curl's default `Expect`, a 64 MB `-T`, against a server that sends a `100`, stops reading and
  answers a second later. With both windows opened to 1 GB, so that the socket holds the body, Curl has BL-7362's gap there too: a 413 that ends the stream is exit 0 with its body in curl 8.24.0 and exit 28 in Curl, a close is exit 16 and
  exit 28. With the default windows both give 0 and 16. A 200 that ends the stream leaves curl itself waiting until `-m`, exit 28.

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 5eb49f09 3d3582e9 87e3711b 6d9ec4d0 4aecf407 47f88e4b c271975f.
- 2026-12-26: Doing -> Done. CI run 52015771372 passed
