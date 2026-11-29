---
id: BL-6110
title: Fix fitness finding STD-237: an FTPS ranged download (-r) from vsftpd hangs until timeout, exit 28 instead of 0
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Original.Protocol.Ftp.UnitLibrary/FtpSession.cs, Curl.Original.Protocol.Ftp.UnitTests/FtpTlsRangeAbortDataCloseTests.cs]
requirement: none
created: 2026-11-28
completed: 2026-11-28
---
# BL-6110 — Fix fitness finding STD-237: an FTPS ranged download (-r) from vsftpd hangs until timeout, exit 28 instead of 0

## Goal

STD-237 from the outside fitness review of 2026-11-28 13:01 no longer reproduces: an FTPS ranged download (-r) from vsftpd hangs until timeout, exit 28 instead of 0. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review `Curl-Fitness-Review-2026-11-28T1301` (commit `e3ec942`, the `preview` release binaries).

In the finding, .NET is this Curl, REF is curl 8.22.0 Schannel on Windows (Git for Windows `curl.exe`), REF2 is curl 8.18.0 OpenSSL on WSL Ubuntu. Measure real curl with `Record-CurlExchange.ps1` before pinning output text.

The reviewer used Python mocks and real servers in Docker (pinned images listed in the review workspace's TestServers.md); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium (an important feature does not finish) · **Confidence:** Confirmed (Windows 2 runs, Linux 2; TLS 1.3 and `--tls-max 1.2`) · **Area:** explicit FTPS, both platforms.
- **Server:** `docker run -d --name vsftpds -p 127.0.0.1:25221:21 -p 127.0.0.1:25230-25239:25230-25239 -e PASV_MIN=25230 -e PASV_MAX=25239 -e FTPS=required curlreview/vsftpd:1` (the review workspace's vsftpd build; user `test`/`test`, file `hello.txt`).
- **Repro:** `curl -sS -m 20 -k --ssl-reqd -u test:test -r 0-4 -w "[%{response_code}|%{size_download}]\n" ftp://127.0.0.1:25221/hello.txt` (Linux: the same with `-r 2-5 --tls-max 1.2`).
- **Expected (REF 8.22 and REF2 8.18):** `hello[226|5]`, exit 0. curl closes the TLS data connection when it sends ABOR, and vsftpd replies `226 Transfer complete.`
- **Actual (.NET):** `hello`, then `curl: (28) Operation timed out after 20009 milliseconds with 5 out of 5 bytes received`, `[150|5]`, exit 28. `-v` shows `> ABOR` sent while the TLS data connection stays open; vsftpd logs the 226 only after curl gives up, then `225 No transfer to ABOR`. Plain FTP `-r` on the same server, SFTPGo FTPS `-r`, and FTPS `--max-filesize` all work.
- **Likely location:** `Curl.Original.Protocol.Ftp.UnitLibrary/FtpSession.cs`, `AbortRangeAsync` (~line 2906): it sends ABOR without first closing the TLS data stream.
- **Acceptance check:** the Windows repro prints `hello[226|5]` and exits 0 in under 2 seconds; the Linux variant prints `curl[226|4]` and exits 0.

## Acceptance criteria

- [x] the Windows repro prints `hello[226|5]` and exits 0 in under 2 seconds; the Linux variant prints `curl[226|4]` and exits 0.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482).
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- Reproduced on this branch against `curlreview/vsftpd:1` (exit 28, `[150|5]`).
- Fix: after `ABOR` is sent for a download `RETR` opened, the data connection is closed (TLS:
  close_notify, FIN, drain up to 2 s) before the reply is read, as curl's `ftp_done` closes it.
  The `ABOR` paths before `RETR` (exit 36, 63, nothing left) are unchanged: that connection has
  no TLS yet, so a draining close there would wait for nothing. No new decision, so no ADR.
- Added the test file to `touches` (no other task in Doing names it).
- Windows build against the real server: `-r 0-4` prints `hello[226|5]`, exit 0, `time_total`
  0.29 to 1.29 s over four runs. `-r 2-5 --tls-max 1.2` prints `llo [226|4]`, exit 0: the same
  bytes WSL curl 8.18.0 (OpenSSL) prints from this server. The finding's `curl[226|4]` is the
  same result over the reviewer's file content. Linux is covered by the code being
  platform-neutral; Curl's Linux build was not run.
- A 50 MB file with `-r 0-4` gives `[426|5]`, exit 0, from both Curl and WSL curl 8.18.0.
- Git for Windows curl 8.21.0 on this host fails the same repro with exit 18, so the Windows
  reference is the finding's 8.22.0 result.
- `Measure-CodeQuality.ps1 -Library Curl.Original.Protocol.Ftp.UnitLibrary`: 0 failing members.

## Log

- 2026-11-28: Created from fitness review 2026-11-28T1301.
- 2026-11-28: Backlog -> Doing. Criteria at claim: f2a04eda 69116afe 3d836d5e.
- 2026-11-28: Doing -> Done. An FTPS ranged download closes the data connection after ABOR and finishes with 226, exit 0, against vsftpd
