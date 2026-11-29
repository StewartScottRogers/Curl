---
id: BL-6131
title: Draw curl's progress meter bytes when a TLS handshake fails inside a CONNECT tunnel
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Console/CurlCommandRunner.cs, Curl.Console.UnitTests/CurlCommandRunnerTunnelHandshakeMeterTests.cs]
requirement: none
created: 2026-11-28
completed:
---
# BL-6131 — Draw curl's progress meter bytes when a TLS handshake fails inside a CONNECT tunnel

## Goal

Without `-s`, a TLS handshake that fails or times out inside an HTTP proxy's CONNECT tunnel writes the same stderr bytes as curl, for `https` and the other TLS schemes.

## Context

Measured by BL-6111 on Windows against curl 8.21.0 Schannel (`C:\Program Files\Git\mingw64\bin\curl.exe`), with a
proxy on `127.0.0.1:23010` forwarding CONNECT, a listener on `:23990` that never answers and one on `:23992` that
reads 10 bytes, sends garbage and closes; command `-m 1 -o NUL -p -x http://127.0.0.1:23010 <url>`.

- curl, `https://` and `imaps://`: the meter's two header lines, `\r` and the zero meter line, then `curl: (35) ...`
  (or `(28) ...`) straight after the line with no newline between them.
- Curl, `https://`: the same, but `\r\n` between the meter line and `curl: (...)`.
- Curl, `imaps://` (so probably every non-HTTP scheme): no meter at all, only the `curl: (...)` line.

A direct `https://127.0.0.1:23992/` with no proxy draws no meter in either. The HTTP handler starts the meter when the
failed connect carries a CONNECT status (`HttpProtocolHandler.Connecting.cs`, CGR-242); measure a refused CONNECT
(407) too, so its bytes stay right. Where the other schemes' meter and its closing newline are written is not yet
traced: start at `Curl.Console/CurlCommandRunner.cs` and widen `touches` as the lane rules allow.

## Acceptance criteria

- [ ] The two commands above write curl's stderr bytes for `https://` and `imaps://` against both listeners, on Windows.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the bytes (ADR-0482).
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-28: Created.
- 2026-11-28: Backlog -> Doing. Criteria at claim: 1d54ae35 ceee0219 3d836d5e.
