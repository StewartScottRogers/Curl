---
id: BL-6108
title: Fix fitness finding STD-201: Windows TELNET: a reset after server data was written still ends with exit 0 and loses the server's last line (STILL OPEN)
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Original.Protocol.Telnet.UnitLibrary/TelnetOutbox.cs, Curl.Original.Protocol.Telnet.UnitLibrary/TelnetProtocolHandler.cs, Curl.Original.Protocol.Telnet.UnitLibrary/CLAUDE.md, Curl.Original.Protocol.Telnet.UnitTests/TelnetProtocolHandlerNegotiationResetTests.cs]
requirement: none
created: 2026-11-28
completed: 2026-11-28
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

- [x] the 20-run loop never prints `0/7`; every run is `0/22` or exits non-zero.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482).
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- Reproduced on this branch with a C# loopback mock, 60 runs each. With a 20 ms pause between the SB requests and `login: `, Curl printed `0/7` in 55 runs; curl 8.21.0 Schannel gave only `0/22` and `56/7`. After the fix Curl gave `0/22` x2 and `56/7` x58; with the two sends back to back, `0/22` x1, `56/0` x58, `56/7` x1. No run printed `0/7`.
- Fix (ADR-1486): on Windows, once upload bytes are sent, a failed read is exit 0 only when two reads' data has been written and nothing was sent since the last; one piece may be only the prompt. Cost: a server whose only data answers the upload and then resets ends in 56 with all data written.
- Added to `touches`: the Telnet library's CLAUDE.md (it states the rule) and `TelnetProtocolHandlerNegotiationResetTests.cs` (the ADR-0482 test). No other task in Doing on origin/work/dark-factory names Telnet.
- New test: `ExecuteAsync_ReadFailsAfterOnlyThePromptCameInItsOwnReadAfterTheUpload_ExitsWith56KeepingTheData`.
- Checks: build 0 warnings, 0 errors; fast tests pass; `Measure-CodeQuality.ps1` for the Telnet library, 0 failing members.

## Log

- 2026-11-28: Created from fitness review 2026-11-28T1301.
- 2026-11-28: Backlog -> Doing. Criteria at claim: eb271d27 69116afe 3d836d5e.
- 2026-11-28: Doing -> Done. A Windows TELNET reset after an upload no longer exits 0 with only the prompt written (ADR-1486)
