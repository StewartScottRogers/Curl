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

Not a regression: the removal is deliberate. Cause commit 982b72d5d9 (BL-6189, ADR-1528 decision 2): upstream curl 8.23.0 dropped SMB (docs/DEPRECATE.md "SMB support (removed in 8.23.0)"; the 8.23.0 baseline Gap/Baselines/curl-8.23.0.json has no smb), so `curl -V` of 8.23.0 has no `smb smbs`. SMB moved to the extended protocol Curl.Extended.Protocol.Smb (8d498d2916, BL-6190), served by default; CLAUDE.md says an extension "leaves `curl -V` and `Libcurl` alone". Re-adding smb to the Protocols line would break the drop-in match and the pinned tests (CurlVersionTextTests, ManagedCurlVersionTests). Preview.8 listed it because it targeted curl 8.22.0. Surly recipe `smb-read-a-share` case `curl-has-smb` should probe `curl smb://` working, not the -V line. No code changed.

## Log

- 2026-12-05: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 8dffdf32 6935a381 9c6a6a95 1f55dff0.
- 2026-12-05: Doing -> Blocked. Not a regression: curl 8.23.0 dropped SMB (ADR-1528); smb is an extension that leaves curl -V alone. Needs Stewart to confirm the report is declined.
- 2026-12-05: Blocked -> Deferred. Not a regression: curl 8.23.0 removed SMB (DEPRECATE.md; ADR-1528, BL-6189), so curl -V leaves smb smbs out; Curl serves smb:// as an extended protocol (BL-6190). Surly's -V check should test a transfer instead
