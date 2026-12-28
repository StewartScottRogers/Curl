---
id: BL-7441
title: Stop an HTTP/2 or HTTP/3 upload at a limited rate when its answer arrives
priority: Normal
assignee: Claude
pipeline: direct
depends-on: [BL-7428]
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpRequestBodyWriter.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2StreamConnection.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http3StreamConnection.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7441 — Stop an HTTP/2 or HTTP/3 upload at a limited rate when its answer arrives

## Goal

Curl reads what the server answers while `--limit-rate` holds an HTTP/2 or HTTP/3 upload back, and stops the upload at a refusal, as curl 8.24.0 does.

## Context

Found by session lane 3 on 2026-12-27 during BL-7435, which does this for HTTP/1.x. Measured on Windows with curl 8.24.0, `-sSv -HExpect: --limit-rate 2000` and a body of 12000 bytes, with `--data-binary` and with `-T`, against loopback HTTP/2 and HTTP/3
servers that answer after 1.5 s and then keep the stream's window open:

- a 413, with its stream ended or left open: curl stops after 4000 bytes, writes `HTTP error before end of send, stop sending` and `abort upload after having sent 4000 bytes`, and resets the stream over HTTP/2. Curl sends all 12000 bytes and writes neither line.
- a 401 answered with `--anyauth` (HTTP/2): curl gives the rest up and sends the second request on the same connection; Curl sends the whole body first.
- a 200: curl delivers it at once and sends the body on; Curl delivers it once the body is sent.

`HttpRequestBodyWriter.DelayUnlessStoppedAsync` waits for the rate without reading the stream when there is no `HttpEarlyResponseConnection`; a `-T` body waits in the read of its paced source. BL-7428 changes how these streams are read while a body is sent.

## Acceptance criteria

- [x] In the cases above Curl stops, or goes on, where curl does, with its `-v` lines, measured against curl 8.24.0 on Windows and Linux.
- [x] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins it (ADR-0482).
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Measured with curl 8.24.0 on Windows (LibreSSL) and in a Linux container, `-sSv -HExpect: --limit-rate 2000` and 12000 bytes, against loopback HTTP/2 and HTTP/3 servers that act 1.5 s after the request head:

- 413, 200 and 401 with `--anyauth`, with `--data-binary` and `-T`: Curl now writes the same lines and gives the same exit code on both platforms. While the rate holds the body, `IHttpStreamConnection.IsStoppedWhileWaitingAsync` takes the frames that arrive.
- A 401 with fewer than 2000 bytes left (5999 at 2000 a second): curl writes `Need to rewind`, `Keep sending data to get tossed away`, `Ignoring the response-body` and then `abort upload after having sent 4000 bytes`; Curl does too (`HttpRequestBodyWriter.StoppedAtStreamRateWait`).
- The connection closed (exit 16) or reset (56), the stream reset (92), and a close after a whole 200 (18) end the transfer at once; a GOAWAY that spares the stream does not.
- The same wait runs while the body's source is awaited: `-T .` over HTTP/2 stops at a 413 after the 3 bytes the pipe had given, as in curl.
- HTTP/3, a 413 that ends its stream without STOP_SENDING: curl hangs until `-m`. Not copied; the row of BL-7382 in `Known-Upstream-Curl-Defects.md` now names `--limit-rate` too (ADR-1611).

Left as it was, on Windows only: after a reset curl also writes `Failed receiving HTTP2 data: 56(...)` and `Send failure: Connection was reset`, and after a GOAWAY and a time-out `closing connection #0` for `left intact`. With `-T -` curl on Windows blocks in its own read of standard input, so it takes the answer only after the body, and reports the stop after all of it.

Also fixed: an HTTP/2 upload held up by the window after an early 2xx (BL-7428's code) could hang, about 1 in 700 runs under load. A window update made each read of the response complete at once, so the reads kept their turn and the upload never got it (`HttpUploadTurns.AwaitResponseAsync`). None of 120000 runs hung after the fix.

Tests: `HttpLimitRateStreamResponseTests`. Its time-limit case found that a cancelled wait looped for ever over HTTP/2; the wait now ends with the cancellation.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 68bdf9e4 40307d67 c271975f.
- 2026-12-27: Doing -> Done. CI run 52219299301 passed
