---
id: BL-7337
title: End a WebSocket over HTTP/3 with exit 0 when the server stops reading with H3_NO_ERROR
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Wire/Http3, Wire/Quic, Original/Protocols/Ws]
requirement: none
created: 2026-12-24
completed:
---
# BL-7337 — End a WebSocket over HTTP/3 with exit 0 when the server stops reading with H3_NO_ERROR

## Goal

A WebSocket over HTTP/3 whose whole message arrived ends with exit 0, as over HTTP/1.1 and HTTP/2.

## Context

Surly's report of 2026-12-24 against v0.4.0-preview.31: `Documentation/Bug-Reports/2026-12-24T0844-Curl-bug-report.md` in the Surly repository, number 1. Reported, not measured here: `--ws-extended-connect h3` prints the message, then `curl: (2) The server asked QUIC stream 0 to stop sending, with application error 256.`, in 10 of 10 runs.
256 is `H3_NO_ERROR`: the server needs no more of the request. RFC 9114 section 4.1 says a client must not discard a complete response because of it.

## Acceptance criteria

- [ ] STOP_SENDING with `H3_NO_ERROR` after a complete response or a WebSocket close ends with exit 0; with another error code, or before the response is complete, it still fails.
- [ ] A plain HTTP/3 upload whose server answers early and stops reading with `H3_NO_ERROR` is checked too, against curl 8.24.0.
- [ ] A focused unit test in each changed library's own `.UnitTests` project fails before the fix and passes after it (ADR-0482).
- [ ] The built Curl is run against a local server the way the report does, after the last code change, on Windows and Linux.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 285fba8d 6d5baf5c 342a5f31 24bacccb c271975f.
