---
id: BL-7440
title: Word -v as curl does for an HTTP/2 401 during the wait for 100 Continue
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-7428]
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.UploadReports.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.RequestBodySending.cs]
requirement: none
created: 2026-12-27
completed:
---
# BL-7440 — Word -v as curl does for an HTTP/2 401 during the wait for 100 Continue

## Goal

`-v` has curl 8.24.0's lines when an HTTP/2 body still held for `100 Continue` is given up because its 401 is answered with a second request.

## Context

Found by session lane 3 on 2026-12-27 during BL-7436. Measured on Windows and Linux with curl 8.24.0, `-sSv --http2-prior-knowledge --anyauth -u u:p -HExpect:100-continue --expect100-timeout 9 --data-binary @<8 MB>`, against a loopback HTTP/2 server that
answers 401 with a Digest challenge during the wait. After the head's last header curl writes `close instead of sending N more bytes`, `HTTP error before end of send, stop sending`, `abort upload`, `Ignoring the response-body` and `setting size while ignoring`.
Curl writes `Need to rewind upload for next request` and `Ignoring the response-body`. Both send the second request on the same connection. Over HTTP/1.1 Curl has curl's lines (BL-6481).

## Acceptance criteria

- [ ] Curl's `-v` lines for that 401 are curl's, measured against curl 8.24.0 on Windows and Linux, with 2000 bytes or more and with fewer; HTTP/3 is measured too.
- [ ] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins it (ADR-0482).
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: e000228e 40307d67 c271975f.
