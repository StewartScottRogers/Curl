---
id: BL-7457
title: Explain two HTTP/2 and HTTP/3 early-response upload differences left after BL-7428
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpEarlyResponseConnection.cs]
requirement: none
created: 2026-12-27
completed:
---
# BL-7457 — Explain two HTTP/2 and HTTP/3 early-response upload differences left after BL-7428

## Goal

The two differences from curl 8.24.0 that BL-7428 left without a task are each reproduced and fixed, or recorded with why not.

## Context

Both found by session lane 2 on 2026-12-27 while doing BL-7428; neither has a known cause. BL-7448 is a different case (an upload from standard input).

1. Linux, HTTP/2: an h2c server (`--http2-prior-knowledge`) answers 200 early and then resets the TCP connection during a 64 MB
   `-T <file> -H 'Expect:'` upload, with `-m 90`. curl 8.24.0 exits 18; Curl exited 55. Both wrote the response body.
2. Windows, native HTTP/3: once, Curl wrote nothing and reported `000` at `-m 5` where the server had answered 200 and left the
   stream open: `curl -q -s -m 5 -o NUL -w '%{http_code} upload=%{size_upload} download=%{size_download}' -H 'Expect:' -T <64 MB
   file> -k --http3-only https://127.0.0.1:<port>/`, against a loopback HTTP/3 test server that reads 65536 bytes, waits 1 s,
   sends 200 and keeps the stream. Not seen again in over 30 repeats.

## Acceptance criteria

- [ ] The Linux reset case is measured again with curl 8.24.0 and Curl, and Curl gives curl's exit code and body, or an ADR amendment records why it does not.
- [ ] The HTTP/3 run is repeated at least 100 times; a reproduction is fixed with a focused unit test (ADR-0482), or the Notes record that none came.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 139da76c 0621b005 c271975f.
