---
id: BL-7383
title: Write the 100 Continue of an HTTP/2 upload when it arrives, not with the final response
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpRequestBodyWriter.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.RequestBodySending.cs]
requirement: none
created: 2026-12-24
completed: 2026-12-26
---
# BL-7383 — Write the 100 Continue of an HTTP/2 upload when it arrives, not with the final response

## Goal

Curl writes the head of a `100 Continue` that arrives during an HTTP/2 upload at once, as curl 8.24.0 does.

## Context

Measured by session lane 6 on 2026-12-24 on Linux during BL-7362, against a cleartext server on the same computer that reads the HEADERS, sends a 100 and then nothing:
`curl -sSi -m 6 --http2-prior-knowledge -T <64 MB file> http://127.0.0.1:<port>/`, with `-H Expect:` and with `-H "Expect: 100-continue"`, and with 1 GB and default flow-control windows.
curl 8.24.0 has written `HTTP/2 100` when `-m` ends it; Curl has written nothing. When a final response follows, Curl writes both heads then. It was so before BL-7362 as well. HTTP/3 was not measured.

## Acceptance criteria

- [x] In each case above Curl has written the 100's head before `-m` ends it, as curl 8.24.0 does, and HTTP/3 is measured for the same.
- [x] A focused unit test in the changed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482) and is platform-neutral.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Each 1xx head is now written to the header output when it is read, over every HTTP version, and an HTTP/2 upload that waits for its window reads the interim heads that have arrived (`HttpResponseHeadReader.WriteInterimHead`,
  `Http2StreamConnection.FrameTakenWhileSending`).
- Measured on 2026-12-26 with curl 8.24.0 and Curl on Windows and Linux: a 64 MB and a small `-T` and a GET, with `-H Expect:` and `-H "Expect: 100-continue"`, against a server that sends one or two 100s and then nothing, a 413, a 200
  or a reset. In all HTTP/2 cases both have written the 100's head seconds before `-m` ends them.
- HTTP/3, measured: curl writes the 100's head during a held-up upload, Curl does not. BL-7382 corrects that.
- A held-up HTTP/1.1 upload still keeps the 100 unwritten: BL-7418. A 200 that ends an HTTP/2 stream whose upload is held up gives 28 with curl and 0 with Curl (ADR-1950 point 7); the same rule cuts an upload short when the server
  goes on reading: BL-7417. When the header output itself fails on a 103, the exit (23) and `%{http_code}` (103) now agree with curl's; `%{size_header}` does not: BL-7419.
- Http 3606 tests and nine consumer suites pass; the gates give 100% lines and branches, 0 failing members.

## Log

- 2026-12-24: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: cdc2b067 47f88e4b c271975f.
- 2026-12-26: Doing -> Done. CI run 52063939510 passed
