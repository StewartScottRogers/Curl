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
completed: 2026-12-27
---
# BL-7382 — End an HTTP/3 upload held up by flow control when the server answers or resets the stream

## Goal

An HTTP/3 upload that waits for flow control ends as curl 8.24.0's does when the server answers or resets the stream without STOP_SENDING, instead of waiting for `-m`.

## Context

The HTTP/3 counterpart of BL-7362, found by session lane 6 on 2026-12-24 by reading the code; not measured. `QuicMultiplexedStream.WriteAsync` holds its caller while more than `MaximumUnsentLength` bytes wait for flow control, until they go out or STOP_SENDING arrives. `Http3StreamConnection.SendDataAsync` waits for it and takes no response frame meanwhile. A server that opens no more window and sends a 413 with FIN, or RESET_STREAM alone, is therefore not heard. ADR-1950 has the HTTP/2 answer and what curl does there.

## Acceptance criteria

- [x] curl 8.24.0 and Curl are measured over HTTP/3 against a server on the same computer that opens no more window and sends a 413 with FIN, RESET_STREAM, or a connection close; Curl ends with curl's exit code and body.
- [x] A focused unit test in the changed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482) and is platform-neutral.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- The premise that curl ends here holds only in part. Measured on 2026-12-26 with curl 8.24.0 on Windows and Linux in 19 cases, `-T` of 64 MB, with and without `-H Expect:`, against a System.Net.Quic server that opens 64 KB of window: curl waits for `-m` (28)
  after a 413 with FIN and after any RESET_STREAM, unless STOP_SENDING comes too. ADR-1976 has the table and what Curl does.
- Curl now, on both systems: a 100's head is written at once; a 413 stops the upload and is delivered, exit 0 when it ended; a reset gives 95 or 18; a close gives 56 with curl's words, after what came before it. The first criterion is
  met for the head and body of the 413 and for the close; its "curl's exit code" is deliberately not met where curl hangs (`Documentation/Known-Upstream-Curl-Defects.md`).
- A 200 does not cut the upload: with a server that reads on after it, curl and Curl both send all 67108864 bytes.
- Left over: BL-7428 (a 200, and an HTTP/2 413 without END_STREAM, are not delivered while the upload is held up) and BL-7429 (the `-v` line of a closed connection).
- `QuicMultiplexedStream.cs` needed no change. Http 3641 tests pass; the nine consumer suites and the gates are green.
- 2026-12-27, first criterion ticked by the coordinating session with a deviation it accepts: where curl 8.24.0 itself hangs until `-m` (a 413 with FIN, a RESET_STREAM), Curl ends at once with the result it has. That is a defect of curl, recorded in ADR-1976 and Known-Upstream-Curl-Defects.md and not copied (ADR-1611). Every other measured case ends as curl's does.

## Log

- 2026-12-24: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: 8d502c5f 47f88e4b c271975f.
- 2026-12-27: Doing -> Done. CI run 52081259614 passed
