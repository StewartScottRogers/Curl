---
id: BL-7569
title: End --http2-prior-knowledge at an HTTP/1.1 server with exit 16 whatever the timing
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Wire/Http2, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests]
requirement: none
created: 2026-12-28
completed:
---
# BL-7569 — End --http2-prior-knowledge at an HTTP/1.1 server with exit 16 whatever the timing

## Goal

`--http2-prior-knowledge` against a server that speaks only HTTP/1.1 ends as curl 8.24.0 does, whenever the server answers or closes.

## Context

The conformance auditor of audit 20261228-151006 (seed 4592, cases 77 and 84, `--http2` and `--http2-prior-knowledge`) saw curl 8.24.0 end with exit 16 and Curl with exit 56, without its HEADERS frame sent. It did not file it, because ADR-0871 excludes those options on Windows.

The coordinating session measured `-sS -v --http2-prior-knowledge` with Record-CurlExchange.ps1 and preview.33: both send 117 bytes and end with exit 16 and the same error. So the 56 depends on when the server answers or closes. One difference is steady: before `closing connection #0` curl writes `* Remote peer returned unexpected data while we expected SETTINGS frame.  Perhaps, peer does not support HTTP/2 properly.` and `* nghttp2 shuts down connection with error 1: PROTOCOL_ERROR`, and Curl writes neither.

## Acceptance criteria

- [ ] Measured against curl 8.24.0, several runs each: the server answers at once on connect, after the preface, after HEADERS, and closes or resets after its answer; with `--http2-prior-knowledge`, and with `--http2` where the HTTP/2 framing is reached. Exit code, error text and `-v` lines are the same, or Notes say which run differs and why.
- [ ] Fake-connection tests pin the early answer and the early close without real time.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 37b7db1f 9a763fef c271975f efc6e1b7.
