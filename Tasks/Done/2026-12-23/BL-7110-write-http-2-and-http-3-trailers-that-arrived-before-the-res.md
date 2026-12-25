---
id: BL-7110
title: Write HTTP/2 and HTTP/3 trailers that arrived before the response failed
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.ResponseBody.cs]
requirement: none
created: 2026-12-22
completed: 2026-12-23
---
# BL-7110 — Write HTTP/2 and HTTP/3 trailers that arrived before the response failed

## Goal

A response that fails after its trailers arrived still writes them where curl does.

## Context

Measured while doing BL-7014 with curl 8.24.0 over HTTP/3 (`Record-CurlExchange.ps1 -Http3StalledOrigin -Http3EndStream -Http3Frames 'H :status: 200','D ok\n','H x-t: 1','D more'`, `-sS -i`): curl's stdout holds `ok` then `x-t: 1` before it exits 56; Curl exits 56 with the same message and writes no trailer line. Only measured over HTTP/3; HTTP/2 and `-D` were not measured.

## Acceptance criteria

- [x] A unit test in `Curl.Original.Protocol.Http.UnitTests` pins that the trailer line is written when the response fails after it.
- [x] What curl does over HTTP/2 and with `-D` is measured and recorded in Notes.
- [x] The changed library stays inside the four quality gates.

## Notes

Measured with curl 8.24.0 (`Record-CurlExchange.ps1`). Over HTTP/3 (status, data, trailers, more data): exit 56, the trailer line written to `-i` and to `-D`, `%{size_header} %{num_headers}` 23 1, `< x-t: 1` in `-v` before the closing line. Over HTTP/2: trailers without END_STREAM exit 92 and write no trailer line; trailers with END_STREAM followed by DATA exit 0; trailers on a short or long `content-length` write no trailer line. So only HTTP/3 (and the chunked case already there) writes stored trailers on a failure.

Cause: `CopyBodyAsync` wrote only `body.TrailerBytes` on a failure, which a stream transport does not fill. Fix: `WriteStoredTrailersAsync`. `%{size_header}` not counting stream trailers is left to BL-7048 (STD-570).

## Log

- 2026-12-22: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 877557ae 49a637f6 ea11ad42.
- 2026-12-23: Doing -> Done. CI run 51310824410 passed on Windows, Linux and quality; macOS tests are skipped
