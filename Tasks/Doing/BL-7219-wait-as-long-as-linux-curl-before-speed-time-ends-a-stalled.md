---
id: BL-7219
title: Wait as long as Linux curl before --speed-time ends a stalled upload (STD-588)
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/StreamConnection.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7219 — Wait as long as Linux curl before --speed-time ends a stalled upload (STD-588)

## Goal

On Linux, an upload whose server stops reading ends with exit 28 when curl 8.24.0 would end it, not about 12 s earlier.

## Context

Split from BL-7055. Measured 2026-12-23 in WSL Ubuntu with curl 8.24.0 (/home/stewart_rogers/l2m/curl), `nc -l | sleep 60` as the server, a 30 MB `-T` over HTTP, `-Y 1 -m 60`: `[28 21.36]` with `-y 2` and `[28 24.36]` with `-y 5`, size_upload 2786816. `--trace-ascii` shows curl sending one more piece each second for about 14 s after the server stopped reading. Read, not measured: Linux reports a socket writable only once a third of its send buffer is free, so curl's one-second speed-check wake sends bytes an asynchronous send that waits for writability does not, and each keeps the speed above 1 B/s. That WSL has no dotnet, so Curl's side needs a Linux host or CI.

## Acceptance criteria

- [ ] The measured case reports the same exit code and a time within 2 s of curl's on Linux, and a server that resumes reading after 12 s receives the whole message with exit 0.
- [ ] A unit test pins the behaviour without a socket.
- [ ] Changed libraries stay inside the four quality gates and their fast tests pass.

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: f4a7fcb3 8e82c51a 9d90c317.
