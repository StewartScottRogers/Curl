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
completed:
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

- [ ] After a `100 Continue`, a 413 from a server that has stopped reading ends the upload with curl 8.24.0's exit code and body, measured on Windows and on Linux.
- [ ] After a `100 Continue`, a whole 200 with `Connection: close` from such a server does the same, measured on Windows and on Linux.
- [ ] After a `100 Continue`, a close by such a server does the same, measured on Windows and on Linux.
- [ ] Curl gives curl 8.24.0's exit code and writes the same body in each row above, on Windows and on Linux.
- [ ] A server that echoes a 64 MB upload as it reads it is measured with both, and Curl ends as curl does.
- [ ] A focused unit test in the changed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482) and is platform-neutral.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- HTTP/2 is not part of this task. Measured for BL-7362 by session lane 3 on 2026-12-24 on Linux, cleartext, `--http2-prior-knowledge` and curl's default `Expect`, a 64 MB `-T`, against a server that sends a `100`, stops reading and
  answers a second later. With both windows opened to 1 GB, so that the socket holds the body, Curl has BL-7362's gap there too: a 413 that ends the stream is exit 0 with its body in curl 8.24.0 and exit 28 in Curl, a close is exit 16 and
  exit 28. With the default windows both give 0 and 16. A 200 that ends the stream leaves curl itself waiting until `-m`, exit 28.

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 5eb49f09 3d3582e9 87e3711b 6d9ec4d0 4aecf407 47f88e4b c271975f.
