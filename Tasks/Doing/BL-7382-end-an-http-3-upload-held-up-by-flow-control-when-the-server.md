---
id: BL-7382
title: End an HTTP/3 upload held up by flow control when the server answers or resets the stream
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http3StreamConnection.cs, Wire/Quic/Curl.Quic.UnitLibrary/QuicMultiplexedStream.cs]
requirement: none
created: 2026-12-24
completed:
---
# BL-7382 — End an HTTP/3 upload held up by flow control when the server answers or resets the stream

## Goal

An HTTP/3 upload that waits for flow control ends as curl 8.24.0's does when the server answers or resets the stream without STOP_SENDING, instead of waiting for `-m`.

## Context

The HTTP/3 counterpart of BL-7362, found by session lane 6 on 2026-12-24 by reading the code; not measured. `QuicMultiplexedStream.WriteAsync` holds its caller while more than `MaximumUnsentLength` bytes wait for flow control, until they go out or STOP_SENDING arrives. `Http3StreamConnection.SendDataAsync` waits for it and takes no response frame meanwhile. A server that opens no more window and sends a 413 with FIN, or RESET_STREAM alone, is therefore not heard. ADR-1950 has the HTTP/2 answer and what curl does there.

## Acceptance criteria

- [ ] curl 8.24.0 and Curl are measured over HTTP/3 against a server on the same computer that opens no more window and sends a 413 with FIN, RESET_STREAM, or a connection close; Curl ends with curl's exit code and body.
- [ ] A focused unit test in the changed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482) and is platform-neutral.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: 8d502c5f 47f88e4b c271975f.
