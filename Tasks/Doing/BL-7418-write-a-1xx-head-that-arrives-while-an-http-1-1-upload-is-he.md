---
id: BL-7418
title: Write a 1xx head that arrives while an HTTP/1.1 upload is held up
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpEarlyResponseConnection.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.RequestBodySending.cs]
requirement: none
created: 2026-12-26
completed:
---
# BL-7418 — Write a 1xx head that arrives while an HTTP/1.1 upload is held up

## Goal

Curl writes a 1xx head that arrives while an HTTP/1.1 upload is held up at once, as curl 8.24.0 does.

## Context

Left over from BL-7383, which does so for HTTP/2 and for every request whose body has gone out. Measured by session lane 3 on 2026-12-26 on Windows and Linux with `-sSiN -m 7 --http1.1 -T <64 MB file>` against a cleartext server on
the same computer that reads the head, sends `100 Continue` and then neither reads nor sends:

- `-H Expect:`, the 100 at once or after 1.5 s: curl writes `HTTP/1.1 100 Continue` when it arrives. Curl writes nothing, not even when `-m` ends it (28 for both).
- `-H "Expect: 100-continue"`, the 100 after 1.5 s, when the wait has run out: the same.

The response is read beside the upload by `HttpEarlyResponseConnection` (ADR-1928), which keeps the bytes until the body is sent.

## Acceptance criteria

- [ ] In the three cases above, and with `-T -` from a slow source, Curl writes the 100's head when it arrives, measured against curl 8.24.0 on Windows and Linux.
- [ ] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins it (ADR-0482).
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-26: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 82579316 40307d67 c271975f.
