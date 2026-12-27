---
id: BL-7436
title: Write the rest of curl's -v lines for an HTTP/2 upload given up at a 401
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.UploadReports.cs]
requirement: none
created: 2026-12-27
completed:
---
# BL-7436 — Write the rest of curl's -v lines for an HTTP/2 upload given up at a 401

## Goal

`-v` has curl 8.24.0's lines when an HTTP/2 or HTTP/3 upload under way is given up because its `401` or `407` is answered with a second request.

## Context

Left over from BL-7412, which does this for HTTP/1.1. Measured on Windows with curl 8.24.0, `-sSv --http2-prior-knowledge --anyauth -u u:p -HExpect: -T <8 MB file>`, against a loopback HTTP/2 server that opens no more window and answers `401` with a
Digest challenge and a body after 1 s. After the head's last header curl writes

```
* Need to rewind upload for next request
* close instead of sending 7869034 more bytes
* Keep sending data to get tossed away
* Ignoring the response-body
* setting size while ignoring
```

then the empty line, then `abort upload after having sent 130966 bytes` and `Connection #0 to host ... left intact`. Curl writes the first and the third line only. `ReportRunningUploadGivenUpForAuthRetry` in `HttpProtocolHandler.UploadReports.cs`
leaves the second out because an HTTP/2 head without `Content-Length` reads as closing its connection there; `ReportIgnoredBody` is given `discardsBody && !upload.CutShort`. HTTP/3 is not measured.

## Acceptance criteria

- [ ] Curl's `-v` lines for that `401`, over HTTP/2 and HTTP/3, are curl 8.24.0's, measured on Windows and Linux.
- [ ] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins it (ADR-0482).
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 0e7ed52f 40307d67 c271975f.
