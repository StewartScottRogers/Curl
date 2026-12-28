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
completed: 2026-12-27
---
# BL-7447 — Match curl on a cut reply head with a refused Content-Length or a refused line after 103

## Goal

These cut reply heads give curl's result.

## Context

Found in BL-7401 to BL-7404, measured against curl 8.24.0 on Windows. Measure again before pinning. After `HTTP/1.1 200 OK\r\n` then close: with `Content-Length: 1` and `Content-Length: 2`, curl exits 18 over ws and Curl 0; with `Content-Length: 99999999999999999999`, Curl writes an extra `* Overflow Content-Length: value` line over http. After `103 E`, `A: 1`, CRLF, then `\r\n\r`, num_headers is 0 in curl and 1 in Curl. Over ws curl refuses a second `Location` at once, Curl only when the head ends.

## Acceptance criteria

- [x] Each case gives curl 8.24.0's exit code, -v lines, -D file and -w numbers through curl.exe.

## Notes

ws refuses a header once a byte of the next line is in, and a cut head with an acted-on Content-Length above zero ends with exit 18. Outside these cases, filed as a follow-up: the `with 0 out of N bytes received` wording under -m, and two -v closing lines. Commit: 'fix(http,ws): BL-7447 BL-7443 BL-7444 frame, keep and order a cut reply head's lines as curl does' (one commit: the three share the reply head readers). Compared with curl 8.24.0 through curl.exe on Windows and the linux-x64 build in a container without network. ADR-1980 and ADR-1981 updated.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: cd3ee7aa.
- 2026-12-27: Doing -> Done. CI run 52124707912 passed
