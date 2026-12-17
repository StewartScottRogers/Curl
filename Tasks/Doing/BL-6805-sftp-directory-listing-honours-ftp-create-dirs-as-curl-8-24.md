---
id: BL-6805
title: SFTP directory listing honours --ftp-create-dirs, as curl 8.24.0
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ssh/Curl.Original.Protocol.Ssh.UnitLibrary/Sftp/SftpDirectoryListing.cs]
requirement: none
created: 2026-12-16
completed:
---
# BL-6805 — SFTP directory listing honours --ftp-create-dirs, as curl 8.24.0

## Goal

`curl --ftp-create-dirs sftp://host/missing/dir/` creates the missing directory before listing it, as curl 8.24.0.

## Context

Filed by BL-6785 (ADR-1641 step 3). Upstream `sftp: honor --ftp-create-dirs [426]`: `lib/vssh/libssh2.c` `ssh_state_sftp_readdir_init` retries a failed `OPENDIR` through `SSH_SFTP_CREATE_DIRS_INIT` once when `ftp_create_missing_dirs` is set and the status is NO_SUCH_PATH or NO_SUCH_FILE. Not measured with a real server (no sshd on this host; cases 3990 and 3991 need one); the source is the evidence. Curl creates directories only for uploads (`SftpFileUpload`); `SftpDirectoryListing` fails on the first status.

## Acceptance criteria

- [ ] OPENDIR failing with status 2 or 10 under `--ftp-create-dirs` creates the path as an upload does and opens it again once; a second failure ends as now.
- [ ] A focused unit test in Curl.Original.Protocol.Ssh.UnitTests uses the existing fake SFTP server.
- [ ] `dotnet build` is clean, `dotnet test --filter "TestCategory!=Integration"` is green and `Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates.

## Notes

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 2dce1185 41bafdf9 5f6ca825.
