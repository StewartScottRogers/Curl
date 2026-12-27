---
id: BL-7412
title: Say what is left of a running upload when a 401 is answered with a resend
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.UploadReports.cs]
requirement: none
created: 2026-12-26
completed:
---
# BL-7412 — Say what is left of a running upload when a 401 is answered with a resend

## Goal

`-v` has curl 8.24.0's lines when an HTTP/1.1 upload under way is given up because its `401` or `407` is answered with a second request.

## Context

Found by session lane 3 on 2026-12-26 during BL-7410. Measured on Windows with curl 8.24.0 and Curl: `curl -sSv -HExpect: --anyauth -u u:p -T <8 MB file> http://127.0.0.1:<port>/`, against a server that stops reading after 1 MB and answers `401`
with a Digest challenge and `Content-Length: 4`. Both resend the whole body on a new connection and exit 0. After the head's last header curl writes

```
* Need to rewind upload for next request
* close instead of sending 6689386 more bytes
* Keep sending data to get tossed away
```

and Curl writes only the first line. When the `401` has `Connection: close`, curl leaves out the `close instead of sending` line but keeps the third. libcurl 8.24.0 writes the same on Linux. `ReportHeldUploadAbandonedForAuthRetry` in
`HttpProtocolHandler.UploadReports.cs` already writes the line for a body still held for `100 Continue`, with the limit of 2000 bytes and the `NTLM send, ` and `NEGOTIATE send, ` prefixes.

## Acceptance criteria

- [ ] Curl's `-v` lines for that `401`, kept open and closing, are curl 8.24.0's, for `-T` and `--data-binary`.
- [ ] A focused unit test in the changed library's own `.UnitTests` project pins them (ADR-0482) and is platform-neutral.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-26: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: d453b591 c87e639f c271975f.
