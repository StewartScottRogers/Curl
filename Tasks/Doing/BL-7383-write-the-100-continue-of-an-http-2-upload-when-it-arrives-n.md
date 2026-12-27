---
id: BL-7383
title: Write the 100 Continue of an HTTP/2 upload when it arrives, not with the final response
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpRequestBodyWriter.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.RequestBodySending.cs]
requirement: none
created: 2026-12-24
completed:
---
# BL-7383 — Write the 100 Continue of an HTTP/2 upload when it arrives, not with the final response

## Goal

Curl writes the head of a `100 Continue` that arrives during an HTTP/2 upload at once, as curl 8.24.0 does.

## Context

Measured by session lane 6 on 2026-12-24 on Linux during BL-7362, against a cleartext server on the same computer that reads the HEADERS, sends a 100 and then nothing:
`curl -sSi -m 6 --http2-prior-knowledge -T <64 MB file> http://127.0.0.1:<port>/`, with `-H Expect:` and with `-H "Expect: 100-continue"`, and with 1 GB and default flow-control windows.
curl 8.24.0 has written `HTTP/2 100` when `-m` ends it; Curl has written nothing. When a final response follows, Curl writes both heads then. It was so before BL-7362 as well. HTTP/3 was not measured.

## Acceptance criteria

- [ ] In each case above Curl has written the 100's head before `-m` ends it, as curl 8.24.0 does, and HTTP/3 is measured for the same.
- [ ] A focused unit test in the changed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482) and is platform-neutral.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: cdc2b067 47f88e4b c271975f.
