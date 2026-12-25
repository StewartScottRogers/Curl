---
id: BL-7139
title: Match curl on a cut reply head's colon-less last line, dropped folded line and lone-CR header count
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary, Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitLibrary]
requirement: none
created: 2026-12-23
completed:
---
# BL-7139 — Match curl on a cut reply head's colon-less last line, dropped folded line and lone-CR header count

## Goal

The three differences BL-7127 left in a reply head the peer's close cuts off no longer differ from curl 8.24.0.

## Context

Measured in BL-7127 (ADR-1778) against the official curl 8.24.0 Windows build: (1) over HTTP/1.1, `200 OK`, `bad`, close is exit 0 with `bad` left out of `-D`; Curl exits 8 (`ws` already matches). (2) over `ws`, `101`, `Upgrade: websocket`, a space, close: curl's `-v` shows the header with no line ending, Curl shows none; over both, curl's `-v` also shows any unfinished line (`< Z: par`), Curl does not. (3) over HTTP/1.1, `103`, a lone carriage return, close: exit 52 in both, but `%{num_headers}` is 0 in curl and 1 in Curl.

## Acceptance criteria

- [ ] Each of the three cases gives curl 8.24.0's exit code, `-v` lines, `-D` file and `-w` numbers through `curl.exe`.
- [ ] A focused unit test in each changed library's `.UnitTests` project, seen to fail first.

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-25: Backlog -> Doing. Criteria at claim: 273f4c3f 9382e6d3.
