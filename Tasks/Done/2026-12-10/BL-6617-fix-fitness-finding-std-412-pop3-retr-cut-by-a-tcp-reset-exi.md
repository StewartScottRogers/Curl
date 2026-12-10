---
id: BL-6617
title: Fix fitness finding STD-412: POP3 RETR cut by a TCP reset exits 0 with a truncated message; curl exits 56
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Pop3/Curl.Original.Protocol.Pop3.UnitLibrary/Pop3ControlChannel.cs, Original/Protocols/Pop3/Curl.Original.Protocol.Pop3.UnitTests/FitnessStd412Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6617 â€” Fix fitness finding STD-412: POP3 RETR cut by a TCP reset exits 0 with a truncated message; curl exits 56

## Goal

STD-412 from the outside fitness review of 2026-12-10T1200 no longer reproduces: POP3 RETR cut by a TCP reset exits 0 with a truncated message; curl exits 56. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `STD-412`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, winget curl 8.18.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium (silent truncated download) · **Confidence:** Confirmed (Windows 3 runs, Linux 1) · **Area:** POP3 · **Platforms:** Windows, Linux
- **Mock:** greets `+OK mock`, CAPA `+OK\r\nUSER\r\nSASL PLAIN LOGIN\r\n.\r\n`, AUTH PLAIN `+ ` then `+OK`; to RETR sends `+OK\r\npartial body\r\n`, waits 0.3 s, then resets (`SO_LINGER` on, timeout 0, close) without the `.` terminator.
- **Repro:** `curl -sS -m 10 pop3://u:p@127.0.0.1:<p>/1 -w "\n[%{exitcode}]\n"`
- **Expected** (System32 curl 8.23.0): `partial body`, then `curl: (56) Recv failure: Connection was reset`, exit 56 (Linux: `Connection reset by peer`, 56).
- **Actual:** `partial body`, `[0]`, exit 0, nothing on stderr.
- **Likely location:** `Original/Protocols/Pop3/Curl.Original.Protocol.Pop3.UnitLibrary/Pop3ControlChannel.cs`: `TryFillAsync` catches `IOException` and returns end of stream, so a reset reads like a clean close. (A clean FIN without `.` correctly exits 0 in both.)
- **Acceptance check:** the repro exits 56 with `curl: (56) Recv failure: Connection was reset`; the same mock closing with a FIN still exits 0.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the repro exits 56 with `curl: (56) Recv failure: Connection was reset`; the same mock closing with a FIN still exits 0.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Pop3/Curl.Original.Protocol.Pop3.UnitTests/FitnessStd412Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: Pop3ControlChannel.TryFillAsync swallowed every IOException as end of stream, so a reset mid-RETR read like a clean close and exited 0.
Fix: TryFillAsync remembers the failure; ReadChunkAsync throws Pop3ReceiveFailedException (Recv failure text from CurlSocketErrorText, else "Failure when receiving data from the peer"); ReceiveBodyAsync ends with exit 56, keeps what was written and sends no QUIT. A clean close still ends the body with exit 0. Line reads (status lines) are unchanged.
Test: FitnessStd412Tests (reset per OS, bytes written and no QUIT, clean close exits 0); the old mid-body read-failure test now expects exit 56.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 7188fdcb 391bfcb6 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. RETR body cut by a reset exits 56 with Recv failure; clean close still 0
