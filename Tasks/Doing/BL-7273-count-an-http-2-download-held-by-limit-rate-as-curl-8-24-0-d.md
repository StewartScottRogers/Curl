---
id: BL-7273
title: Count an HTTP/2 download held by --limit-rate as curl 8.24.0 does at a timeout (STD-571)
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests]
requirement: none
created: 2026-12-23
completed:
---
# BL-7273 — Count an HTTP/2 download held by --limit-rate as curl 8.24.0 does at a timeout (STD-571)

## Goal

`%{size_download}`, the timeout message and the output file say what curl 8.24.0 says.

## Context

Measured in BL-7208 (2026-12-23, build at 46cb3acc6e) against curl 8.24.0 and a loopback stand-in. h2c mock: HEADERS 200 with `content-length: 300000`, then DATA frames of 16384 bytes as the windows allow. `curl -sS -m 3 --http2-prior-knowledge --limit-rate 1K -o out -w "%{size_download}" http://127.0.0.1:P/`. curl: counter and message 8192, `out` 8192 bytes. Curl: counter and message 16384, `out` 4096 bytes. Windows (twice) and Linux alike. The finding's own check (they agree, upload not 0) passes. Not checked: other frame sizes and rates.

## Acceptance criteria

- [ ] A unit test pins the counter, the message and the bytes written at the timeout.
- [ ] The built curl and curl 8.24.0 give the same three numbers for the command above.

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 052b874a 8df8d56d.
