---
id: BL-7140
title: Count an RTSP header line still unread when -m cuts the head off in num_headers
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitLibrary/RtspReplyReader.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7140 — Count an RTSP header line still unread when -m cuts the head off in num_headers

## Goal

Curl counts in `%{num_headers}` a whole header line that `-m` cut off before a following byte made it readable.

## Context

Found by BL-7109. Measured with curl 8.24.0 (Windows): `RTSP/1.0 200 OK\r\nCSeq: 1\r\n` then silence with `-m 3` reports `%{num_headers}` 1. Read only in Curl: `RtspReplyReader.CarryStalledHeadAsync` takes the report's header lines from the parser, which has not been given the unread line, so it reports 0.

## Acceptance criteria

- [x] The measured case reports `num_headers` 1, pinned by a unit test in `Curl.Original.Protocol.Rtsp.UnitTests`.


## Notes

- 2026-12-23 (lane 7). Commit 90620f46e4: the held line, when whole and after a status line, is counted in num_headers. The two new unit test rows failed before the fix and pass after; Rtsp 483 passed; library at 100% line and branch, 0 failing members. The measurement is the task's (not repeated). The solution-wide build and test were not run.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 91314832.
- 2026-12-23: Doing -> Done. CI run 51375791079 passed
