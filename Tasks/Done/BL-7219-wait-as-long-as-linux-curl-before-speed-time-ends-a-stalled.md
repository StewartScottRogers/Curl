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
completed: 2026-12-25
---
# BL-7219 — Wait as long as Linux curl before --speed-time ends a stalled upload (STD-588)

## Goal

On Linux, an upload whose server stops reading ends with exit 28 when curl 8.24.0 would end it, not about 12 s earlier.

## Context

Split from BL-7055. Measured 2026-12-23 in WSL Ubuntu with curl 8.24.0 (/home/stewart_rogers/l2m/curl), `nc -l | sleep 60` as the server, a 30 MB `-T` over HTTP, `-Y 1 -m 60`: `[28 21.36]` with `-y 2` and `[28 24.36]` with `-y 5`, size_upload 2786816. `--trace-ascii` shows curl sending one more piece each second for about 14 s after the server stopped reading. Read, not measured: Linux reports a socket writable only once a third of its send buffer is free, so curl's one-second speed-check wake sends bytes an asynchronous send that waits for writability does not, and each keeps the speed above 1 B/s. That WSL has no dotnet, so Curl's side needs a Linux host or CI.

## Acceptance criteria

- [x] The measured case reports the same exit code and a time within 2 s of curl's on Linux, and a server that resumes reading after 12 s receives the whole message with exit 0.
- [x] A unit test pins the behaviour without a socket.
- [x] Changed libraries stay inside the four quality gates and their fast tests pass.

## Notes

Cause: Linux reports a socket writable only once a third of its send buffer is free, but `send` takes any free room. curl sends one 65536-byte
buffer at each one-second speed-check wake (`--trace-time`: 12 of them after the server stopped); .NET's send waited for writability.
Fix (ADR-1946): on Linux `StreamConnection.WriteAsync` waits before each send until the socket is writable or a second has passed, then sends
without blocking. Sending into all free room at once was tried and still ended 9 to 13 s early.

Measured 2026-12-24 in WSL, curl 8.24.0 and a linux-x64 build of the final code, loopback mocks, `-Y 1`, as exit and time for `-y 2` / `-y 5`:
- SMTP 32 MB, server stops 12 s after `354`: curl 0 12.1 / 12.1; Curl 0 12.2 / 12.2, whole mail (before: 28 at 8.0 / 12.0).
- SMTP, server stops 60 s: curl 28 20.1 / 23.1; Curl 28 21.0 / 24.1 (before: 8.0 / 12.0).
- HTTP `-T` 30 MB to `nc -l | sleep 40`: curl 28 21.3 / 24.2; Curl 28 22.1 / 25.0 (before: 9.0 / 12.0).

Not measured: TLS uploads (they write through the stream under the TLS layer and are unchanged), macOS, and any Linux but WSL's.
## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: f4a7fcb3 8e82c51a 9d90c317.
- 2026-12-25: Doing -> Done. CI run 51748380252 passed
