---
id: BL-6112
title: Fix fitness finding STD-239: SFTP %{ftp_entry_path} is empty after an upload or a failed download; curl reports the home directory
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Original.Protocol.Ssh.UnitLibrary/Sftp/SftpFileUpload.cs, Curl.Original.Protocol.Ssh.UnitLibrary/Sftp/SftpFileDownload.cs, Curl.Original.Protocol.Ssh.UnitLibrary/Sftp/SftpSessionSlot.cs, Curl.Original.Protocol.Ssh.UnitLibrary/SshProtocolHandler.cs, Curl.Original.Protocol.Ssh.UnitTests/Cgr267Tests.cs]
requirement: none
created: 2026-11-28
completed: 2026-11-28
---
# BL-6112 — Fix fitness finding STD-239: SFTP %{ftp_entry_path} is empty after an upload or a failed download; curl reports the home directory

## Goal

STD-239 from the outside fitness review of 2026-11-28 13:01 no longer reproduces: SFTP %{ftp_entry_path} is empty after an upload or a failed download; curl reports the home directory. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review `Curl-Fitness-Review-2026-11-28T1301` (commit `e3ec942`, the `preview` release binaries).

In the finding, .NET is this Curl, REF is curl 8.22.0 Schannel on Windows (Git for Windows `curl.exe`), REF2 is curl 8.18.0 OpenSSL on WSL Ubuntu. Measure real curl with `Record-CurlExchange.ps1` before pinning output text.

The reviewer used Python mocks and real servers in Docker (pinned images listed in the review workspace's TestServers.md); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows and Linux; atmoz/sftp and SFTPGo) · **Area:** SFTP write-out, both platforms.
- **Server:** `atmoz/sftp:alpine@sha256:c5fb9e4b…` with user `test:test` on `127.0.0.1:25622` (OpenSSH; Git for Windows curl needs the review workspace's `10-wincng-kex.sh` init script).
- **Repro:**
  - `curl -sS -k -u test:test -T loc.txt -w "[%{ftp_entry_path}]\n" sftp://127.0.0.1:25622/upload/ep.txt`
  - `curl -sS -k -u test:test -o /dev/null -w "[%{ftp_entry_path}]\n" sftp://127.0.0.1:25622/upload/nope`
- **Expected (REF and REF2):** `[/]` for both (the second exits 78 with "Could not open remote file for reading: No such file or directory").
- **Actual (.NET):** `[]` for both, with the same exit codes and stderr. A successful download or listing prints `[/]`. The same gap shows with `-a -T`, `--ftp-create-dirs -T` and `-Q bogus` (exit 21).
- **Likely location:** `Curl.Original.Protocol.Ssh.UnitLibrary/Sftp/SftpFileUpload.cs` never calls `SftpFileDownload.ReportingEntryPath`; in `SftpFileDownload.cs` the error paths after `HomeDirectoryAsync` skip it.
- **Acceptance check:** both repros print `[/]`.

## Acceptance criteria

- [x] both repros print `[/]`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482).
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- Fix: `SftpFileUpload` reports the home directory on the results it returns, as the download
  and the listing already do; `SshProtocolHandler.TransferAsync` adds it, through the new
  `SftpSessionSlot.ReportingEntryPath`, to a failure thrown after `REALPATH .` (failed open,
  unknown `-Q` command), which the transfer classes cannot report because they throw.
- Touches widened to `SftpSessionSlot.cs`, `SshProtocolHandler.cs` and `Cgr267Tests.cs` for
  that thrown path; no other task in Doing on `origin/work/dark-factory` names them.
- The repros are pinned end to end through the handler against `InMemorySshServer`
  (`Cgr267Tests`: upload, overwriting upload, missing download, `-Q bogus`), asserting
  `TransferReport.FtpEntryPath`; there is no real SFTP server here, so the expected `[/]`
  is the finding's own REF and REF2 measurement.
- No ADR: matching curl's measured output, no design choice.
- `Measure-CodeQuality.ps1 -Library Curl.Original.Protocol.Ssh.UnitLibrary`: 100% line and
  branch, 0 failing members.

## Log

- 2026-11-28: Created from fitness review 2026-11-28T1301.
- 2026-11-28: Backlog -> Doing. Criteria at claim: 21929d19 69116afe 3d836d5e.
- 2026-11-28: Doing -> Done. SFTP uploads and failures after REALPATH report the home directory as %{ftp_entry_path}.
