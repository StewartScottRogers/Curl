---
id: BL-6113
title: Fix fitness finding STD-240: FTP %{ftp_entry_path} is / for the second URL on a reused connection; curl reports empty
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Original.Protocol.Ftp.UnitLibrary/FtpSession.cs, Curl.Protocol.Abstractions.UnitLibrary/TransferReport.cs, Curl.Original.Protocol.Ftp.UnitTests/FtpProtocolHandlerKeptConnectionTests.cs, Curl.Original.Protocol.Ftp.UnitTests/FtpProtocolHandlerConnectOnlyTests.cs]
requirement: none
created: 2026-11-28
completed: 2026-11-28
---
# BL-6113 — Fix fitness finding STD-240: FTP %{ftp_entry_path} is / for the second URL on a reused connection; curl reports empty

## Goal

STD-240 from the outside fitness review of 2026-11-28 13:01 no longer reproduces: FTP %{ftp_entry_path} is / for the second URL on a reused connection; curl reports empty. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review `Curl-Fitness-Review-2026-11-28T1301` (commit `e3ec942`, the `preview` release binaries).

In the finding, .NET is this Curl, REF is curl 8.22.0 Schannel on Windows (Git for Windows `curl.exe`), REF2 is curl 8.18.0 OpenSSL on WSL Ubuntu. Measure real curl with `Record-CurlExchange.ps1` before pinning output text.

The reviewer used Python mocks and real servers in Docker (pinned images listed in the review workspace's TestServers.md); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows vs REF; Windows and Linux vs REF2) · **Area:** FTP write-out, both platforms.
- **Server:** `docker run -d --name vsftpd -p 127.0.0.1:25222:21 -p 127.0.0.1:25240-25249:25240-25249 -e PASV_MIN=25240 -e PASV_MAX=25249 -e FTPS=off curlreview/vsftpd:1` (user `test`/`test`).
- **Repro:** `curl -sS -u test:test -o /dev/null -o /dev/null -w "[%{ftp_entry_path}|%{num_connects}]" ftp://127.0.0.1:25222/hello.txt ftp://127.0.0.1:25222/hello.txt`
- **Expected (REF and REF2):** `[/|2][|1]`, exit 0.
- **Actual (.NET):** `[/|2][/|1]`, exit 0.
- **Likely location:** `Curl.Original.Protocol.Ftp.UnitLibrary/FtpSession.cs` (~line 380, `FtpEntryPath = entryPath`) sets it for reused connections; curl sets it only on the transfer that sent PWD.
- **Acceptance check:** the repro prints `[/|2][|1]`.

## Acceptance criteria

- [x] the repro prints `[/|2][|1]`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482).
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- Reproduced on this branch with `Record-CurlExchange.ps1 -Ftp` and two URLs: curl (Schannel) printed `[/|2][|1]`, Curl `[/|2][/|1]`. After the fix Curl prints `[/|2][|1]`, exit 0.
- Fix: `FtpSession.ResumeKeptConnection` no longer takes up the kept entry path for the report; the kept connection still holds it, so `CWD` back to it is unchanged.
- `CURLOPT_CONNECT_ONLY` on a kept connection now reports no entry path too, for the same reason (no `PWD` is sent); `ConnectOnlyAsync_KeptConnection_SendsNothingAndHandsItBack` updated. Not measured separately: it follows from curl filling the value only on the transfer that sends `PWD`.
- No ADR: a plain match of curl's measured output.
- `touches` widened to the FTP tests and the `TransferReport.FtpEntryPath` doc comment; no task in Doing named them.
- Checks: `dotnet build` clean, fast tests green (115 test projects), `dotnet format --verify-no-changes` clean on the changed files, `Measure-CodeQuality.ps1 -Library Curl.Original.Protocol.Ftp.UnitLibrary` 0 failing members. `Curl.Protocol.Abstractions.UnitLibrary` was not measured: only an XML doc comment changed there.

## Log

- 2026-11-28: Created from fitness review 2026-11-28T1301.
- 2026-11-28: Backlog -> Doing. Criteria at claim: 5ce1d43b 69116afe 3d836d5e.
- 2026-11-28: Doing -> Done. %{ftp_entry_path} is empty for a transfer that reuses an FTP connection, as curl's is
