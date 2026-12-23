---
id: BL-7109
title: Report the status of an RTSP reply whose head stalls, and write a partial RTSP/ after an interim reply
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitLibrary/RtspReplyReader.cs]
requirement: none
created: 2026-12-22
completed:
---
# BL-7109 — Report the status of an RTSP reply whose head stalls, and write a partial RTSP/ after an interim reply

## Goal

Curl matches curl 8.24.0 for an RTSP head that stalls after its status line, and for a partial `RTSP/` left after a 1xx reply.

## Context

Found while working BL-7018, measured on curl 8.24.0 Windows with `Record-CurlExchange.ps1 -Script`. (1) `RTSP/1.0 200 OK\r\n` then silence with `-i -m 3`: curl exits 28 with `%{response_code}` 200 and `%{size_header}` 17; Curl reports 000 (the report reaches a cancellation only after a 1xx, see `RtspReplyReader.InterimHeadDataKey`). (2) `RTSP/1.0 199 X`, a CSeq line, blank line, then `RTS` and close: both exit 52, but curl writes `RTS` to the header output (size_header 30) and Curl does not (27).

## Acceptance criteria

- [ ] Both cases give curl's output, pinned by unit tests in `Curl.Original.Protocol.Rtsp.UnitTests`.

## Notes

## Log

- 2026-12-22: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 1bcb8677.
