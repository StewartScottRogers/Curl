---
id: BL-7456
title: Word the -m message and the closing -v lines of a cut reply head as curl 8.24.0 does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests, Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitLibrary, Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitTests]
requirement: none
created: 2026-12-27
completed:
---
# BL-7456 — Word the -m message and the closing -v lines of a cut reply head as curl 8.24.0 does

## Goal

These three cut or whole reply heads give curl's `-v` lines.

## Context

Found in BL-7447, measured against curl 8.24.0 on Windows and Linux; measure again before pinning. (1) `200`, `Content-Length: 5`, `A: 1`, held open under `-m`: curl says `... with 0 out of 5 bytes received`, Curl `with 0 bytes received`, over http and ws. (2) `200`, `Content-Length: 99999999999999999999`, `A: 1`, closed: over http curl writes `shutting down connection #0`, Curl `Connection #0 to host ... left intact`. (3) `103`, `A: 1`, empty line, `200`, empty line: over ws curl writes `* no chunk, no close, no size. Assume close to signal end`, Curl does not.

## Acceptance criteria

- [ ] Each case gives curl 8.24.0's `-v` lines through curl.exe.
## Notes

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 7619efe8.
