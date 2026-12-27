---
id: BL-7447
title: Match curl on a cut reply head with a refused Content-Length or a refused line after 103
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests, Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitLibrary, Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitTests]
requirement: none
created: 2026-12-27
completed:
---
# BL-7447 — Match curl on a cut reply head with a refused Content-Length or a refused line after 103

## Goal

These cut reply heads give curl's result.

## Context

Found in BL-7401 to BL-7404, measured against curl 8.24.0 on Windows. Measure again before pinning. After `HTTP/1.1 200 OK\r\n` then close: with `Content-Length: 1` and `Content-Length: 2`, curl exits 18 over ws and Curl 0; with `Content-Length: 99999999999999999999`, Curl writes an extra `* Overflow Content-Length: value` line over http. After `103 E`, `A: 1`, CRLF, then `\r\n\r`, num_headers is 0 in curl and 1 in Curl. Over ws curl refuses a second `Location` at once, Curl only when the head ends.

## Acceptance criteria

- [ ] Each case gives curl 8.24.0's exit code, -v lines, -D file and -w numbers through curl.exe.

## Notes

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: cd3ee7aa.
