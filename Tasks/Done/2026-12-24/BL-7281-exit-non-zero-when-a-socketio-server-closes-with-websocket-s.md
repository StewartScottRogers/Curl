---
id: BL-7281
title: Exit non-zero when a socketio server closes with WebSocket status 1011
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Extended/Protocols/SocketIo/Curl.Extended.Protocol.SocketIo.UnitLibrary, Extended/Protocols/SocketIo/Curl.Extended.Protocol.SocketIo.UnitTests, Documentation/Planning/Decisions]
requirement: none
created: 2026-12-23
completed: 2026-12-24
---
# BL-7281 — Exit non-zero when a socketio server closes with WebSocket status 1011

## Goal

A `socketio://` run that the server ends with a WebSocket Close frame of status 1011 exits non-zero and names the cause.

## Context

The Socket.IO Close 1011 case of fitness finding EXT-250 (review of 2026-12-23T0615), left when BL-7211 re-checked it. BL-7033 fixed the other two socketio cases (half a frame, TCP close), and ADR-1749 treats any WebSocket Close frame as a normal end.

Measured 2026-12-23 with the Windows and Linux builds of `work/dark-factory` against a C# stand-in: after the handshake it sends `42["first",1]` and then Close with status 1011. `curl -q -sS socketio://127.0.0.1:P/` prints `["first",1]` and exits 0 on both platforms. Half a frame and TCP close exit 8.

Decide which other Close statuses are a normal end (1000 and 1001 at least) and record it, amending ADR-1749.

## Acceptance criteria

- [x] The command above exits non-zero and its message names the 1011 status, pinned by a platform-neutral unit test.
- [x] A Close 1000 still exits 0.
- [x] ADR-1749 states which statuses end the run normally.
- [x] Changed libraries stay inside the four quality gates.

## Notes

Done in the `fix(socketio): BL-7281` commit, ADR-1884 (1000, 1001 and no status end normally). Cause: the session only
knew that a Close frame had arrived, not its status. Pinned by `SocketIoCloseStatusTests` (3 cases failed before). The
built curl against a loopback stand-in on Windows: `["first",1]`, `curl: (8) Socket.IO server closed the WebSocket with
status 1011`, exit 8. Not run on Linux.

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 2cb725a6 406113b4 a9b38b72 aa16e487.
- 2026-12-24: Doing -> Done. CI run 51552329735 passed
