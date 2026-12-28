---
id: BL-7404
title: Keep a refused last header line of a cut reply head in -D, -v and num_headers as curl 8.24.0 does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests, Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitLibrary, Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitTests]
requirement: none
created: 2026-12-25
completed: 2026-12-27
---
# BL-7404 — Keep a refused last header line of a cut reply head in -D, -v and num_headers as curl 8.24.0 does

## Goal

A cut head keeps its last header line as curl keeps it.

## Context

Found in BL-7139. `HTTP/1.1 200 OK\r\nLocation: /a\r\nLocation: /b\r\n` then close (also a last line `A: 1\rB`): curl 8.24.0 exits 0, keeps both lines in -D and -v and counts them in num_headers, over http and ws. ADR-1778 has Curl drop a last line curl would refuse from -D and the count. Measure again and correct ADR-1778.

## Acceptance criteria

- [x] Each case in Context gives curl 8.24.0's exit code, -v lines, -D file and -w numbers over http and ws through curl.exe.
- [x] A focused unit test in each changed library's .UnitTests project, seen to fail first.

## Notes

Context cases r1 and r2, with r7, r8 and r10-r12, give curl's numbers over http and ws. ADR-1981 corrects ADR-1778. r3 over ws and r9 over http still differ, filed as follow-ups. Measured with curl 8.24.0 on Windows only (no 8.24.0 on Linux: WSL has 8.18.0, Docker closed).
- 2026-12-27, Linux: all 54 cases of BL-7401 to BL-7404 and their neighbours run over http and ws in a Debian 13 container with no network (curl 8.24.0 built from source; Curl published for linux-x64 from the head of work/dark-factory). curl gives the same output as on Windows in every case measured on both, and Curl differs from curl in the same cases as on Windows, all filed (BL-7443, BL-7444, BL-7447). Nothing differs on Linux only.

## Log

- 2026-12-25: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: 51937988 184db2a0.
- 2026-12-27: Doing -> Done. CI run 52100096410 passed
