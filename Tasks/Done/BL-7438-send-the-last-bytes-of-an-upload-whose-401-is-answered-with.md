---
id: BL-7438
title: Send the last bytes of an upload whose 401 is answered with a resend
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpEarlyResponseConnection.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpRequestBodyWriter.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.UploadReports.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7438 — Send the last bytes of an upload whose 401 is answered with a resend

## Goal

Curl sends the last bytes of an HTTP/1.1 upload and keeps its connection, as curl 8.24.0 does, when fewer than 2000 are left as a 401 or 407 that a second request answers arrives.

## Context

Found by session lane 3 on 2026-12-27 during BL-7412. When fewer than 2000 bytes of the body are left as a 401 or 407 that is answered with a second request arrives, curl 8.24.0 does not close the connection: it sends the rest and sends the second request
on the same connection. Curl cuts the upload short, closes the connection and opens a new one; the transfer succeeds both ways.

Measured on Windows over HTTP/1.1 with `-sSv -HExpect: --anyauth -u u:p --limit-rate 1000 --data-binary @<3000 bytes>`; the server answers after 1.3 s, with 1000 bytes left. curl's lines after the head's last header are `Need to rewind upload for next request`,
`Keep sending data to get tossed away`, `Ignoring the response-body`, `setting size while ignoring`, the empty line, and `upload completely sent off: 3000 bytes`. With `Connection: close`, or with no second request to follow, curl stops at once.
A write held up with so little left is not measured: the socket's buffers take it, so in practice it takes a limited rate.

The upload is stopped at the status line (`HttpEarlyResponseConnection.StopsSending`), before it is known whether a second request follows. Until BL-7435 Curl sent the whole body first at a limited rate, and so kept the connection here too.

## Acceptance criteria

- [x] In the case above Curl sends the rest and reuses the connection, with curl's `-v` lines, measured against curl 8.24.0 on Windows and Linux; `Connection: close` and a 401 with no second request still stop the upload.
- [x] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins it (ADR-0482).
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Session lane 3, 2026-12-27. Measured over HTTP/1.1 with curl 8.24.0 and Curl on Windows and Linux, 20 cases at `--limit-rate 1000`: 401 and 407, open and closing, `--data-binary`, `-T`, `-F`, chunked, after an `Expect` wait that ran out, 1999 and 2000 bytes left.
  - curl sends the rest and reuses the connection for a 401 or 407 with up to 1999 bytes left. It closes the connection at 2000, and for a chunked body, a closing response, and a 401 with no second request.
  - Curl now does the same in all 20, in output, exit code, `-v` lines and what the server receives. The one difference left is the `-v` wording of a closing 401 with no second request (BL-7439).
- A held-up write, forced on Windows with a body 1000 bytes longer than what curl gets out before the socket is full: curl sends the rest. If the server closes without reading, curl ends with exit 55, `Send failure: Connection was reset`; Curl does too,
  where it used to repeat the request on a new connection. If the server reads on, both reuse the connection; Curl leaves out `Keep sending data to get tossed away` when the rest has gone out before it reads the 401.
- Full run on 2026-12-27, for BL-7433 too: Http 3708 tests and the nine consumer suites passed, format clean, Http at 100% lines and branches with no failing member. Both measurements were repeated with the native build on Windows.
- Curl counts what is left in whole writes of at most 64 KiB, so a held-up last write that curl has almost finished can still close the connection.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 17648c72 40307d67 c271975f.
- 2026-12-27: Doing -> Done. CI run 52108094122 passed
