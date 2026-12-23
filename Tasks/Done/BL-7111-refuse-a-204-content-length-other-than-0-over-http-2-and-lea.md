---
id: BL-7111
title: Refuse a 204 content-length other than 0 over HTTP/2, and leave content-length: 0 out of its head
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2StreamConnection.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2ResponseHead.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http3StreamConnection.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/Http2NoContentContentLengthTests.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/Http2IgnoredBodyLengthTests.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/Http2EmptyResponseDataLineTests.cs]
requirement: none
created: 2026-12-22
completed: 2026-12-22
---
# BL-7111 — Refuse a 204 content-length other than 0 over HTTP/2, and leave content-length: 0 out of its head

## Goal

Over HTTP/2, a 204 with a `content-length` other than `0` exits 92 as curl does, and a 204's `content-length: 0` is not written.

## Context

Measured while doing BL-7014 with curl 8.24.0 (win64 mingw) and `Record-CurlExchange.ps1 -Http2Origin prior-knowledge -Http2Frames 'H! :status: 204|content-length: 3'` with `-sS -i`: curl writes `HTTP/2 204 `, then exits 92 with `curl: (92) Invalid HTTP header field was received: frame type: 1, stream: 1, name: [content-length], value: [3]`; Curl writes the head with the field and exits 0. With `content-length: 0` both exit 0, but curl leaves the field out of the head and Curl writes it. The HTTP/3 side is done in `Http3StreamConnection` (BL-7014).

## Acceptance criteria

- [x] A unit test in `Curl.Original.Protocol.Http.UnitTests` pins exit 92, curl's message and the head written for a 204 with `content-length: 3`.
- [x] A unit test pins that a 204's `content-length: 0` is left out of the head.
- [x] The changed library stays inside the four quality gates.

## Notes

- 2026-12-22 (lane 4): done, commit `fix(http): BL-7111`. Cause: only the HTTP/3 stream applied the 204 rule (BL-7014); it now lives in `Http2ResponseHead` and both use it. Measured again with curl 8.24.0 (nghttp2 1.71.0): `content-length` 3 or `00` exits 92, with `-I` and `-I -X GET` too, so two tests that expected exit 0 for those were corrected; a second `content-length: 0` exits 92 (already so). Curl.Console and Conformance unit tests passed; gates 0 failing members.

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 08bd9757 a67445c4 ea11ad42.
- 2026-12-22: Doing -> Done. CI run 51243180663 passed on Windows, Linux and quality; macOS tests are skipped
