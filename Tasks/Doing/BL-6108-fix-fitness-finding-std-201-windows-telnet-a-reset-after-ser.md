---
id: BL-6108
title: Fix fitness finding STD-201: Windows TELNET: a reset after server data was written still ends with exit 0 and loses the server's last line (STILL OPEN)
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Original.Protocol.Telnet.UnitLibrary/TelnetOutbox.cs, Curl.Original.Protocol.Telnet.UnitLibrary/TelnetProtocolHandler.cs]
requirement: none
created: 2026-11-28
completed:
---
# BL-6108 — Fix fitness finding STD-201: Windows TELNET: a reset after server data was written still ends with exit 0 and loses the server's last line (STILL OPEN)

## Goal

STD-201 from the outside fitness review of 2026-11-28 13:01 no longer reproduces: Windows TELNET: a reset after server data was written still ends with exit 0 and loses the server's last line (STILL OPEN). Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review `Curl-Fitness-Review-2026-11-28T1301` (commit `e3ec942`, the `preview` release binaries).

In the finding, .NET is this Curl, REF is curl 8.22.0 Schannel on Windows (Git for Windows `curl.exe`), REF2 is curl 8.18.0 OpenSSL on WSL Ubuntu. Measure real curl with `Record-CurlExchange.ps1` before pinning output text.

The reviewer used Python mocks and real servers in Docker (pinned images listed in the review workspace's TestServers.md); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium (silent truncation with a success exit code) · **Confidence:** Confirmed (port `0/7` in 7 of 40 runs this round; REF never, in 40) · **Area:** TELNET, Windows build.
- **What changed:** the last fix (commit `0bb630ea9`, BL-6012) covers only an upload that has had no answer yet.
- **Mock server:** on `127.0.0.1:26120`: sends `IAC DO TTYPE`, `DO NEW-ENVIRON`, `DO NAWS`, `DO XDISPLOC`, waits 0.3 s, sends the `SB … SEND` requests and `login: `, then reads; on `quit` it sends `\r\nbye N\r\n\xff\xffff\r\n` and closes while client data is still unread, so the close becomes a reset. `tq.txt` contains `hello quit`.
- **Repro:** `for i in $(seq 1 20); do curl -s -m 6 -t TTYPE=vt100 -t XDISPLOC=host:0 -t NEW_ENV=USER,bob -T tq.txt telnet://127.0.0.1:26120 -o t.bin -w '%{exitcode}/%{size_download} '; done`
- **Expected (REF 8.22.0):** only `0/22`, `56/7` or `55/0`; when the reset destroys the `bye` line after `login: ` was written, curl exits 56.
- **Actual (.NET):** `0/22`, `56/0` and also `0/7` — exit 0 with only `login: ` written; the `bye …` line is missing.
- **Likely location:** `Curl.Original.Protocol.Telnet.UnitLibrary/TelnetOutbox.cs`, `FailedReadIsReceiveError` (`!runsOnWindows || writeFailed || (writeTried && bytesWritten == 0) || (uploadSent && sentSinceDataWritten)`): `NoteDataWritten` clears `sentSinceDataWritten` once `login: ` is written after the upload was sent, so a later Windows reset becomes success through `TelnetProtocolHandler.FailedReadResult`. curl 8.22 returns 56 for a reset while the session is active.
- **Acceptance check:** the 20-run loop never prints `0/7`; every run is `0/22` or exits non-zero.

## Acceptance criteria

- [ ] the 20-run loop never prints `0/7`; every run is `0/22` or exits non-zero.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482).
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-28: Created from fitness review 2026-11-28T1301.
- 2026-11-28: Backlog -> Doing. Criteria at claim: eb271d27 69116afe 3d836d5e.
