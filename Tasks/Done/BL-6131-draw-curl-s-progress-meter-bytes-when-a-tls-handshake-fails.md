---
id: BL-6131
title: Draw curl's progress meter bytes when a TLS handshake fails inside a CONNECT tunnel
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Console/CurlCommandRunner.cs, Curl.Console.UnitTests/CurlCommandRunnerTunnelHandshakeMeterTests.cs, Curl.Console.UnitTests/Cgr242Tests.cs, Curl.Console/CLAUDE.md, Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.Connecting.cs, Curl.Original.Protocol.Http.UnitTests/Cgr242Tests.cs, Documentation/Planning/Decisions/ADR-0990-a-refused-connect-tunnel-is-past-connect-for-the-progress-meter.md]
requirement: none
created: 2026-11-28
completed: 2026-11-28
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

- [x] The two commands above write curl's stderr bytes for `https://` and `imaps://` against both listeners, on Windows.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the bytes (ADR-0482).
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- Measured 2026-11-28 on Windows with `Record-CurlExchange.ps1 -Script` standing in for proxy and
  tunnelled listener (CONNECT answered 200 then garbage, 200 then silence, 200 then close, 407),
  `-m <s> -o NUL -p -x <proxy>`, `https` and `imaps`, against the Schannel curl 8.21.0, 8.22.0 and
  8.23.0: header lines, `\r` and the zero row, then `curl: (N)` with no newline, for every case,
  `-f` 407 (exit 22) included. The built Curl's stderr is byte-identical for garbage and 407; the
  timeout differs only in the millisecond count; the closed tunnel only in which of two receive
  errors the close race gives, as in an earlier run of the same script.
- A refused CONNECT had Curl writing a newline (ADR-0990, BL-3771); no Schannel curl writes one, so
  ADR-1493 supersedes that part and both `Cgr242Tests` follow.
- Plan: the runner draws the unterminated meter for a failed, never-started transfer whose report
  carries a CONNECT status; the HTTP handler no longer reports a first request started for a failed
  CONNECT (a retry still does).
- `touches` widened (no task in Doing names any): the HTTP handler's `Connecting.cs`, both
  `Cgr242Tests.cs`, `Curl.Console/CLAUDE.md` and ADR-0990.
- Not done, filed as BL-6139: curl draws the meter as the CONNECT is sent (`-v` order, a proxy that
  never answers) and draws the `-#` spinner.
- Quality: Console 100/100, no failing member; HTTP 100/100 with one member over complexity
  (`ConnectAndExchangeAsync`, 12), fixed by moving the retry condition into
  `ReportRetryWhoseTunnelFailed`, which leaves that method one decision fewer than before this task.
  The confirming re-run hit its 25-minute limit under load; build and both test projects are green.

## Log

- 2026-11-28: Created.
- 2026-11-28: Backlog -> Doing. Criteria at claim: 1d54ae35 ceee0219 3d836d5e.
- 2026-11-28: Doing -> Done. A transfer that fails in a CONNECT tunnel draws curl's meter with no newline before curl: (N), for every scheme
