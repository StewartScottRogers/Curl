---
id: BL-7401
title: Show a held-open colon-less header line in -v after the -m timeout message, as curl 8.24.0 does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests, Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitLibrary, Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitTests]
requirement: none
created: 2026-12-25
completed: 2026-12-27
---
# BL-7401 — Show a held-open colon-less header line in -v after the -m timeout message, as curl 8.24.0 does

## Goal

A held-open colon-less header line shows in -v as curl shows it.

## Context

Found in BL-7139. Server sends `HTTP/1.1 200 OK\r\nbad\r\n` and holds the connection, `-m 3`: curl 8.24.0 exits 28 and writes, after `Operation timed out ...`, the lines `< bad`, `* Invalid response header`, `* closing connection #0`. Curl also waits and exits 28 since BL-7139 (it exited 8 before) but does not show the two lines. Same after `101 X` + `A: 1` and after `103 E`. Over ws, Curl shows the line as an ordinary header before the timeout message and counts it in num_headers, and waits out `bad\r\nZ`, which curl refuses at once with exit 8.

## Acceptance criteria

- [x] Each case in Context gives curl 8.24.0's exit code, -v lines, -D file and -w numbers over http and ws through curl.exe.
- [x] A focused unit test in each changed library's .UnitTests project, seen to fail first.

## Notes

Commits: 8da31acf22 and follow-ups on work/dark-factory, then 'fix(http,engine): BL-7401 count no head byte shown after the -m timeout message'. Cause: the reply head readers judged a held colon-less line only when it ended. Cases h1-h8 give curl's exit, -v, -D and -w numbers over http and ws. ADR-1980. Measured with curl 8.24.0 on Windows only (no 8.24.0 on Linux: WSL has 8.18.0, Docker closed).
- 2026-12-27, Linux: all 54 cases of BL-7401 to BL-7404 and their neighbours run over http and ws in a Debian 13 container with no network (curl 8.24.0 built from source; Curl published for linux-x64 from the head of work/dark-factory). curl gives the same output as on Windows in every case measured on both, and Curl differs from curl in the same cases as on Windows, all filed (BL-7443, BL-7444, BL-7447). Nothing differs on Linux only.

## Log

- 2026-12-25: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: 51937988 184db2a0.
- 2026-12-27: Doing -> Done. CI run 52100096410 passed
