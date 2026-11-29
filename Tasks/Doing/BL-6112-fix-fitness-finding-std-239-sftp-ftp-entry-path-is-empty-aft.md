---
id: BL-6112
title: Fix fitness finding STD-239: SFTP %{ftp_entry_path} is empty after an upload or a failed download; curl reports the home directory
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Original.Protocol.Ssh.UnitLibrary/Sftp/SftpFileUpload.cs, Curl.Original.Protocol.Ssh.UnitLibrary/Sftp/SftpFileDownload.cs]
requirement: none
created: 2026-11-28
completed:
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

- [ ] both repros print `[/]`.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482).
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-28: Created from fitness review 2026-11-28T1301.
- 2026-11-28: Backlog -> Doing. Criteria at claim: 21929d19 69116afe 3d836d5e.
