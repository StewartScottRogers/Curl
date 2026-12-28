---
id: BL-7402
title: Match curl's -v lines and message for a status line cut after its carriage return
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests, Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitLibrary, Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitTests]
requirement: none
created: 2026-12-25
completed: 2026-12-27
---
# BL-7402 — Match curl's -v lines and message for a status line cut after its carriage return

## Goal

A cut status line ends as curl ends it.

## Context

Found in BL-7139. Server sends `HTTP/1.1 200 OK\r` and closes: curl 8.24.0 -v shows `< HTTP/1.1 200 OK\r` followed on the same line by `Invalid response header`, then an empty reply, exit 52 with the message `Invalid response header`. Curl shows neither and says `(52) Empty reply from server`. Measure again before pinning.

## Acceptance criteria

- [x] Each case in Context gives curl 8.24.0's exit code, -v lines, -D file and -w numbers over http and ws through curl.exe.
- [x] A focused unit test in each changed library's .UnitTests project, seen to fail first.

## Notes

Cases c1-c6 give curl's exit, -v, -D and -w numbers over http and ws. Measured with curl 8.24.0 on Windows only (no 8.24.0 on Linux: WSL has 8.18.0, Docker closed).
- 2026-12-27, Linux: all 54 cases of BL-7401 to BL-7404 and their neighbours run over http and ws in a Debian 13 container with no network (curl 8.24.0 built from source; Curl published for linux-x64 from the head of work/dark-factory). curl gives the same output as on Windows in every case measured on both, and Curl differs from curl in the same cases as on Windows, all filed (BL-7443, BL-7444, BL-7447). Nothing differs on Linux only.

## Log

- 2026-12-25: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: 51937988 184db2a0.
- 2026-12-27: Doing -> Done. CI run 52097891743 passed
