---
id: BL-7337
title: End a WebSocket over HTTP/3 with exit 0 when the server stops reading with H3_NO_ERROR
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Wire/Http3, Wire/Quic, Original/Protocols/Ws, Extended/Features/WebSocketExtendedConnect]
requirement: none
created: 2026-12-24
completed: 2026-12-24
---
# BL-7337 — End a WebSocket over HTTP/3 with exit 0 when the server stops reading with H3_NO_ERROR

## Goal

A WebSocket over HTTP/3 whose whole message arrived ends with exit 0, as over HTTP/1.1 and HTTP/2.

## Context

Surly's report of 2026-12-24 against v0.4.0-preview.31: `Documentation/Bug-Reports/2026-12-24T0844-Curl-bug-report.md` in the Surly repository, number 1. Reported, not measured here: `--ws-extended-connect h3` prints the message, then `curl: (2) The server asked QUIC stream 0 to stop sending, with application error 256.`, in 10 of 10 runs.
256 is `H3_NO_ERROR`: the server needs no more of the request. RFC 9114 section 4.1 says a client must not discard a complete response because of it.

## Acceptance criteria

- [x] STOP_SENDING with `H3_NO_ERROR` after a complete response or a WebSocket close ends with exit 0; with another error code, or before the response is complete, it still fails.
- [x] A plain HTTP/3 upload whose server answers early and stops reading with `H3_NO_ERROR` is checked too, against curl 8.24.0.
- [x] A focused unit test in each changed library's own `.UnitTests` project fails before the fix and passes after it (ADR-0482).
- [x] The built Curl is run against a local server the way the report does, after the last code change, on Windows and Linux.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Reproduced with the built Curl against a scratch `System.Net.Quic` HTTP/3 server (no Surl is installed here): message, then exit 2. Cause: the reply to the server's close met STOP_SENDING and the exception ended the transfer. The fault is in the `--ws-extended-connect h3` extension, not Wire or Ws.
- Fix: a write stopped with `H3_NO_ERROR` is dropped and reading goes on; only the response decides the result. A message cut short is still exit 56, another error code still exit 2. Windows and Linux give the same.
- Plain upload answered early, `-T` 3 MB: curl 8.24.0 and Curl both exit 0, with `H3_NO_ERROR` and with `H3_REQUEST_CANCELLED`; curl reports `%{size_upload}` 65433 where Curl reports 0 (timing of the stop; not changed).

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 285fba8d 6d5baf5c 342a5f31 24bacccb c271975f.
- 2026-12-24: Doing -> Done. CI run 51658024460 passed
