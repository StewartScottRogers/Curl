---
id: BL-7275
title: Resend over HTTP/1.1 when an HTTP/2 GOAWAY says HTTP_1_1_REQUIRED (STD-536 related row)
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests]
requirement: none
created: 2026-12-23
completed: 2026-12-24
---
# BL-7275 — Resend over HTTP/1.1 when an HTTP/2 GOAWAY says HTTP_1_1_REQUIRED (STD-536 related row)

## Goal

A GOAWAY with code 13 and last stream 0 is answered as curl 8.24.0 answers it: the request goes again over HTTP/1.1 on a new connection.

## Context

Measured in BL-7208 (2026-12-23, build at 46cb3acc6e) against curl 8.24.0 and a loopback stand-in. h2c mock: SETTINGS, then GOAWAY(last stream 0, code 13), then close; the next connection is read as HTTP/1.1. `curl -sS -m 4 --http2-prior-knowledge -w "[%{http_code} %{exitcode}]" http://127.0.0.1:P/`. curl writes `* Downgrades to HTTP/1.1` under `-v`, sends `GET / HTTP/1.1` and ends with what that gets: `ok[200 0]` when answered, `[000 52]` when closed. Curl ends `[000 92]`, `HTTP/2 stream 1 reset by curl (error 0xd HTTP_1_1_REQUIRED)`, after one connection. Windows and Linux alike. Only read: ADR-0906 covers RST_STREAM with this code, not GOAWAY.

## Acceptance criteria

- [x] A unit test pins the second connection's HTTP/1.1 request and the answers 0 and 52.
- [x] The built curl gives curl 8.24.0's output on both mocks.

## Notes

- 2026-12-23: Cause: `Http2StreamConnection.GoAwayFailure` did not mark HTTP_1_1_REQUIRED as `RequiresHttp11`, unlike a RST_STREAM. Fixed, and `-v` now writes the stream's failure line before `Downgrades to HTTP/1.1` (measured for both). ADR-0906 amended; `Bl7275Tests`. Built curl matches 8.24.0 in stdout, stderr without -v and exit code on both mocks (Windows). Left different on `-v` only, not filed: curl also writes `* Empty reply from server` and a `Connection #0`/`shutting down connection #0` line before `Issue another request`, where Curl writes `* closing connection #0`.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: f4092c6d 4df961ec.
- 2026-12-24: Doing -> Done. CI run 51534295937 passed
