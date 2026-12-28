---
id: BL-7439
title: Word -v as curl does for an upload stopped by an error that closes the connection
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-7428]
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.UploadReports.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.RequestBodySending.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7439 — Word -v as curl does for an upload stopped by an error that closes the connection

## Goal

`-v` has curl 8.24.0's lines when a status of 300 or above that closes its connection stops an HTTP/1.x upload under way.

## Context

Found by session lane 3 on 2026-12-27 during BL-7435. Measured with curl 8.24.0 over HTTP/1.1, `-sSv -HExpect:`, an upload under way and a 413 with `Connection: close` and a `Content-Length`, on Windows when the server stops reading an 8 MB body
and on Windows and Linux at `--limit-rate`, for `-T` and `--data-binary`; an `Expect` wait that ran out first changes nothing. curl writes the empty line, and after the body `we are done reading and this is set to close, stop send`, `abort upload after having sent N bytes` and
`shutting down connection #0`. Curl writes `HTTP error before end of send, stop sending` and `abort upload after having sent N bytes` before the empty line, as is right for a 413 that keeps the connection. Output, exit code and what is sent are the same.

`ReportUploadStopped` does not look at whether the response closes the connection; `EndSendingBesideTheResponseAsync` already writes curl's lines for a 2xx that does.

## Acceptance criteria

- [x] Curl's `-v` lines for such a 413 are curl's, for `-T` and `--data-binary`, measured against curl 8.24.0 on Windows and Linux; those of a 413 that keeps the connection stay as they are.
- [x] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins it (ADR-0482).
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Measured with curl 8.24.0 on Windows (LibreSSL) and Linux, 31 rows over loopback HTTP/1.1: `-T`, `--data-binary`, `-T -`, `-0`, `--limit-rate`, `-f`, `--max-filesize`, `-m`, `-L`, `--anyauth`, an `Expect` wait run out or still running, and a server that closes, half-closes, resets or stays open. Curl's lines and exit codes are now curl's.

- A status of 300 or above that closes the connection writes nothing at its head. After the body come `we are done reading and this is set to close, stop send`, `abort upload after having sent N bytes` (`abort upload` for a body still held for `100 Continue`) and `shutting down connection #0`. The first line is left out when the server's close ends the body.
- Nothing is written when `-m`, a reset, `-f` or `--max-filesize` ends the transfer, and a redirect or a 401 that is followed keeps its own lines.
- A 413 that keeps the connection has the lines it had.

Not a difference: a reset with 8 MB under way. curl on Linux ends 14 of 20 runs with exit 0 and 6 with 55, Curl all with 56; both platforms' curl changes with the timing.

Tests: `HttpClosingRefusalDuringUploadTests`.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 4ad778c7 40307d67 c271975f.
- 2026-12-27: Doing -> Done. CI run 52219299301 passed
