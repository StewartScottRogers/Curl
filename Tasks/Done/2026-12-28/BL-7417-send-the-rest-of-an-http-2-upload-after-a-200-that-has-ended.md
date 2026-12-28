---
id: BL-7417
title: Send the rest of an HTTP/2 upload after a 200 that has ended, while the server still reads it
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2StreamConnection.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.RequestBodySending.cs]
requirement: none
created: 2026-12-26
completed: 2026-12-27
---
# BL-7417 — Send the rest of an HTTP/2 upload after a 200 that has ended, while the server still reads it

## Goal

An HTTP/2 upload whose server answers `200` early and goes on reading arrives whole, as it does with curl 8.24.0.

## Context

Curl leaves out part of the upload and still ends with exit 0. Measured by session lane 3 on 2026-12-26 on Windows with `-H Expect: -T <64 MB file> --http2-prior-knowledge -w "%{size_upload}"` against a cleartext server on the same computer
that answers `200` with a body and END_STREAM and then takes the rest of the upload, sending no RST_STREAM:

| The server | curl 8.24.0 | Curl |
|---|---|---|
| answers after 200 ms, then reads all 67108864 bytes | exit 0, 67108864 bytes sent | exit 0, 49938324 bytes sent |
| reads 10 MB, answers, then reads the rest | exit 0, 67108864 bytes sent | exit 0, 16711572 bytes sent |

A server that answers a `413` instead gets a cut upload from both, which is right.

ADR-1950's point 7 ends the transfer at a `200` that ends the stream, because curl waits for `-m` when the server never opens its window again. Curl cannot tell that server from one that is still reading, so curl's behaviour,
going on with the upload until it is sent, reset or timed out, is the one that loses nothing. BL-7382 does so for HTTP/3.

## Acceptance criteria

- [x] Both cases are measured again on Windows and Linux, and Curl sends all 67108864 bytes, as curl does.
- [x] ADR-1950's point 7 is amended, with what a server that never opens its window again now gives.
- [x] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins it (ADR-0482).
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Lane 2, 2026-12-27. Measured again on Windows and Linux; the table is in ADR-1950's amendment. Besides the two rows of the
  task, Curl also exited 0 with a cut upload after an early `200` when the server then closed or reset the connection (curl: 18,
  56) and against a server that never reopens its window (curl: 28). Fixed in `Http2StreamConnection`; tests in
  `Http2UploadAfterAnswerTests` (5 of 7 fail without the fix, the other two pin the 413 and RST_STREAM NO_ERROR cuts).
- Left open: on Linux a TCP reset after the early `200` gives 55 without the body (curl: 18 with it), and a `200` is written only after the upload ends (BL-7428), so against a server that stalls Curl gives 28 without the
  head and body curl writes.

## Log

- 2026-12-26: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 1578bf03 39ff19b6 40307d67 c271975f.
- 2026-12-27: Doing -> Done. CI run 52086442952 passed
