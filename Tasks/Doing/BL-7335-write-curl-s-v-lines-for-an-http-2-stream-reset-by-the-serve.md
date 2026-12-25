---
id: BL-7335
title: Write curl's -v lines for an HTTP/2 stream reset by the server and h2c prior knowledge
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary]
requirement: none
created: 2026-12-24
completed:
---
# BL-7335 — Write curl's -v lines for an HTTP/2 stream reset by the server and h2c prior knowledge

## Goal

Curl's -v lines match curl's for an HTTP/2 stream the server resets, and over h2c prior knowledge.

## Context

Seen by session lane 2 on 2026-12-24 during BL-7235, against curl 8.24.0 on Windows. (1) curl writes `* HTTP/2 stream 1 reset by server (error 0x2 INTERNAL_ERROR)` before the `left intact` line, for a GET as for an upload; Curl does not. (2) With `--http2-prior-knowledge` Curl writes `* using HTTP/2` where curl does not. (3) The server closing the connection during an HTTP/2 upload gave curl exit 16 and Curl exit 56 `Recv failure: Connection was aborted` (measured only with the recorder's close; check it first).

## Acceptance criteria

- [ ] Notes hold curl 8.24.0's output for the three cases and Curl gives the same lines and exit code, or says why curl's is a defect.
- [ ] A focused unit test in the library's own `.UnitTests` project pins each corrected behaviour (ADR-0482) and is platform-neutral.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: b58ba4b2 76295156 c271975f.
