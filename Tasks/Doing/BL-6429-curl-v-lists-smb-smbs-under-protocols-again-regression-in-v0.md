---
id: BL-6429
title: curl -V lists smb smbs under Protocols again (regression in v0.4.0-preview.10, Surly report)
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: []
requirement: none
created: 2026-12-05
completed:
---
# BL-6429 — curl -V lists smb smbs under Protocols again (regression in v0.4.0-preview.10, Surly report)

## Goal

`curl -V` lists `smb smbs` in its Protocols line again (between `sftp` and `smtp`), as v0.4.0-preview.8 did and curl 8.23.0 built with SMB does, and Libcurl's `curl_version_info()` `protocols` list matches.

## Context

Surly bug report `Z:\repos\Surly\Documentation\Bug-Reports\2026-12-05T1400-Curl-bug-report.md`, item 1. On v0.4.0-preview.10 (`5742d1e64c`) `curl -V` prints `Protocols: dict file ftp ftps gopher gophers http https imap imaps ipfs ipns ldap ldaps mqtt mqtts pop3 pop3s rtsp scp sftp smtp smtps telnet tftp ws wss` on all platforms; preview.8 (`e3ec942795`) included `smb smbs`. SMB transfers still work. Find the commit between `e3ec942795` and `5742d1e64c` that dropped it (`git log -S smb` on the version/Protocols code; the protocol list is likely built from registered handlers, so a folder move, a registration change or a `curl -V` filter may be the cause). Surly recipe `smb-read-a-share`, case `curl-has-smb`.

## Acceptance criteria

- [ ] `curl -V` on a local build lists `smb smbs` between `sftp` and `smtp` in the Protocols line.
- [ ] Libcurl's `curl_version_info()` protocols list includes `smb` and `smbs`.
- [ ] A unit test pins both, so the list cannot lose SMB again unnoticed.
- [ ] `dotnet build` is clean and the fast tests of the changed projects are green.

## Notes

## Log

- 2026-12-05: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 8dffdf32 6935a381 9c6a6a95 1f55dff0.
