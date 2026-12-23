---
id: BL-7128
title: Report a ws reply status code below 100 as curl does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitLibrary, Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitTests]
requirement: none
created: 2026-12-22
completed:
---
# BL-7128 — Report a ws reply status code below 100 as curl does

## Goal

A `ws` reply with a status code below 100 is reported and written as curl 8.24.0 reports and writes it.

## Context

Found in BL-7013 (ADR-1756). Measured against the official curl 8.24.0 Windows build: `HTTP/1.1 103 Info\r\nLink: </a>\r\n\r\nHTTP/1.1 099 x\r\n\r\n` exits 1, `Unsupported response code in HTTP response`, with `-w` code `099`, size 51 and both heads in `-D`. Curl gives the same exit and message with code `103`, size 33 and only the `103` head. Not measured: the case without the `103`.

## Acceptance criteria

- [ ] The case above gives curl 8.24.0's exit code, `-w` line, stderr and `-D` file through `curl.exe`, and the case without the `103` is measured and matched.
- [ ] A focused unit test in `Curl.Original.Protocol.Ws.UnitTests`, seen to fail first.

## Notes

## Log

- 2026-12-22: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 4703df4f 0bef700a.
