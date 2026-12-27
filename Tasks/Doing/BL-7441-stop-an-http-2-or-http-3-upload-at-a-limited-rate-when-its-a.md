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
completed:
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

- [ ] In the cases above Curl stops, or goes on, where curl does, with its `-v` lines, measured against curl 8.24.0 on Windows and Linux.
- [ ] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins it (ADR-0482).
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 68bdf9e4 40307d67 c271975f.
