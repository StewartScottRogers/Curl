---
id: BL-7335
title: Write curl's -v lines for an HTTP/2 stream reset by the server and h2c prior knowledge
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests, Hosts/Curl/Curl.Console/MultiStateTraceEvents.cs, Hosts/Curl/Curl.Console.UnitTests, Record-CurlExchange.ps1]
requirement: none
created: 2026-12-24
completed: 2026-12-24
---
# BL-7335 — Write curl's -v lines for an HTTP/2 stream reset by the server and h2c prior knowledge

## Goal

Curl's -v lines match curl's for an HTTP/2 stream the server resets, and over h2c prior knowledge.

## Context

Seen by session lane 2 on 2026-12-24 during BL-7235, against curl 8.24.0 on Windows. (1) curl writes `* HTTP/2 stream 1 reset by server (error 0x2 INTERNAL_ERROR)` before the `left intact` line, for a GET as for an upload; Curl does not. (2) With `--http2-prior-knowledge` Curl writes `* using HTTP/2` where curl does not. (3) The server closing the connection during an HTTP/2 upload gave curl exit 16 and Curl exit 56 `Recv failure: Connection was aborted` (measured only with the recorder's close; check it first).

## Acceptance criteria

- [x] Notes hold curl 8.24.0's output for the three cases and Curl gives the same lines and exit code, or says why curl's is a defect.
- [x] A focused unit test in the library's own `.UnitTests` project pins each corrected behaviour (ADR-0482) and is platform-neutral.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Measured with the official curl 8.24.0 for Windows against Record-CurlExchange.ps1 (-Http2Origin prior-knowledge, and alpn over TLS), lines from `Established connection` on, the OPENED stream's header fields and the request head left out:

1. Reset (GET, -d, -T of 2 MB, after head and 5 body bytes, and over TLS): `* HTTP/2 stream 1 reset by server (error 0x2 INTERNAL_ERROR)`, `* Connection #0 to host ... left intact`, exit 92. Curl lacked the first line; it now writes it. HTTP_1_1_REQUIRED already wrote it.
2. h2c prior knowledge and h2 by ALPN: curl writes no `using HTTP/2`, and `--http3-only` writes no `using HTTP/3`. Curl writes neither now (ADR-1938).
3. Server closing during an upload: curl exit 16 (`Error in the HTTP2 framing layer`, or 18 after the head). Curl already did the same. The exit 56 first seen was the recorder's: after `C -` it still wrote WINDOW_UPDATE, which failed and dropped the connection with a reset. The recorder now keeps reading, and both give 16.

Built Curl gives the same lines and exit codes for all of them (checked 2026-12-24).

`--trace-config multi` over h2c: curl writes its `[MULTI] [DO]` lines, `xfer_setup` included, before the `OPENED` line; Curl does too now. The wording of its other multi lines still differs (BL-7366). The DoH resolver still writes `using HTTP/2` (BL-7365).

Gates: `Measure-CodeQuality.ps1 -Library Curl.Original.Protocol.Http.UnitLibrary,Curl.Console` 0 failing members.

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: b58ba4b2 76295156 c271975f.
- 2026-12-24: Doing -> Done. CI run 51723002546 passed
