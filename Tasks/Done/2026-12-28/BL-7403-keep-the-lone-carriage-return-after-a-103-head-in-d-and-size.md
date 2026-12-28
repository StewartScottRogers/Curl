---
id: BL-7403
title: Keep the lone carriage return after a 103 head in -D and size_header, as curl 8.24.0 does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests, Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitLibrary, Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitTests]
requirement: none
created: 2026-12-25
completed: 2026-12-27
---
# BL-7403 — Keep the lone carriage return after a 103 head in -D and size_header, as curl 8.24.0 does

## Goal

The lone carriage return after an interim head is kept.

## Context

Found in BL-7139. Server sends `HTTP/1.1 103 E\r\n\r\n\r` and closes: curl 8.24.0 exits 8 `Invalid status line` with size_header 19 and a -D file ending `\r\n\r\n\r`; Curl gives size_header 18 and drops the last `\r` from -D, over http and ws.

## Acceptance criteria

- [x] Each case in Context gives curl 8.24.0's exit code, -v lines, -D file and -w numbers over http and ws through curl.exe.
- [x] A focused unit test in each changed library's .UnitTests project, seen to fail first.

## Notes

Context case (l1) and l3-l5 give curl's numbers over http and ws; l2 (103 and 'A: 1' then a refused ending) still differs in num_headers, filed as a follow-up. Measured with curl 8.24.0 on Windows only (no 8.24.0 on Linux: WSL has 8.18.0, Docker closed).
- 2026-12-27, Linux: all 54 cases of BL-7401 to BL-7404 and their neighbours run over http and ws in a Debian 13 container with no network (curl 8.24.0 built from source; Curl published for linux-x64 from the head of work/dark-factory). curl gives the same output as on Windows in every case measured on both, and Curl differs from curl in the same cases as on Windows, all filed (BL-7443, BL-7444, BL-7447). Nothing differs on Linux only.

## Log

- 2026-12-25: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: 51937988 184db2a0.
- 2026-12-27: Doing -> Done. CI run 52100096410 passed
