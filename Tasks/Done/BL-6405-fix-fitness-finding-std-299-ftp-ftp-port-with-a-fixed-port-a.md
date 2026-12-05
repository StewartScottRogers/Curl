---
id: BL-6405
title: Fix fitness finding STD-299: FTP `--ftp-port` with a fixed port: after EPRT is refused the port reuses the same local port for PORT; curl re-binds and fails with "bind() failed, ran out of ports"
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary/FtpSession.cs, Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitTests/FtpActivePortRebindAfterEprtRefusedTests.cs]
requirement: none
created: 2026-12-04
completed: 2026-12-05
---
# BL-6405 — Fix fitness finding STD-299: FTP `--ftp-port` with a fixed port: after EPRT is refused the port reuses the same local port for PORT; curl re-binds and fails with "bind() failed, ran out of ports"

## Goal

STD-299 from the outside fitness review of 2026-12-04T2128 no longer reproduces: FTP `--ftp-port` with a fixed port: after EPRT is refused the port reuses the same local port for PORT; curl re-binds and fails with "bind() failed, ran out of ports". Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-04T2128 (`Documentation/Reviews/Curl-Fitness-Review-2026-12-04T2128.md`, finding `STD-299`), run against commit `10825506c7` (the ADR-1540 folder-move merge) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528).

In the finding, .NET is this Curl; REF1 is Windows' own `C:\Windows\System32\curl.exe` 8.23.0 unless the finding names another reference (REF2 Git for Windows `curl.exe` 8.22.0, REF3 WSL Ubuntu curl 8.18.0). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Source paths in the finding use the nested layout of ADR-1540. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows, 3 runs) · **Area:** FTP active mode
- **Server:** `docker run -d --name x-proftpd -e FTPUSER_PASS=secret -e PASV_MIN_PORT=39481 -e PASV_MAX_PORT=39488 -p 127.0.0.1:39480:21 -p 127.0.0.1:39481-39488:39481-39488 curlreview/proftpd:1` (built from the review workspace's `docker/proftpd`; through Docker NAT it answers EPRT and PORT with `500 Illegal … command`).
- **Repro:** `curl -sS -v --ftp-port 127.0.0.1:39621 ftp://127.0.0.1:39480/hello.txt -u ftpuser:secret`, and the range form `--ftp-port 127.0.0.1:39622-39625`.
- **Expected (REF1 8.23.0):** fixed port: `> EPRT |1|127.0.0.1|39621|`, `< 500 …`, `* disabling EPRT usage`, `* bind() failed, ran out of ports`, `curl: (30) bind() failed, ran out of ports`, and no PORT command. Range: PORT uses the next port (`PORT 127,0,0,1,154,199` = 39623).
- **Actual (.NET Windows):** fixed port: after `disabling EPRT usage` it sends `> PORT 127,0,0,1,154,197` (39621 again), gets 500 and ends `curl: (30) Failed to do PORT` (same exit code). Range: PORT reuses 39622 (`154,198`).
- **Likely location:** `Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary/FtpSession.cs`, `WarnEprtRefused` (around line 1843) and the PORT retry after it: curl closes the EPRT listener and binds again for PORT.
- **Acceptance check:** the fixed-port repro prints `curl: (30) bind() failed, ran out of ports` and sends no PORT; the range repro sends `PORT 127,0,0,1,154,199`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the fixed-port repro prints `curl: (30) bind() failed, ran out of ports` and sends no PORT; the range repro sends `PORT 127,0,0,1,154,199`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitTests/FtpActivePortRebindAfterEprtRefusedTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Measured 2026-12-05 with curl 8.23.0 (Schannel) against a PowerShell FTP control-channel mock answering EPRT and PORT with 500: fixed 127.0.0.1:39621 sends EPRT, then '* disabling EPRT usage', '* bind() failed, ran out of ports', exit 30 'bind() failed, ran out of ports', no PORT; range 39622-39625 sends EPRT 39622 then PORT 127,0,0,1,154,199 (39623), then 'Failed to do PORT'. Curl now closes the EPRT listener only after the PORT bind (unit-tested with a port-in-use fake listener).

## Log

- 2026-12-04: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: e22eb8d2 862ac8a8 06ae493a efc6e1b7.
- 2026-12-05: Doing -> Done. FTP --ftp-port keeps the EPRT listener open while binding for PORT: fixed port fails exit 30, range takes the next port
