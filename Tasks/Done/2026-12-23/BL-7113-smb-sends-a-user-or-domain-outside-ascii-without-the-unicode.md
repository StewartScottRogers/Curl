---
id: BL-7113
title: smb sends a user or domain outside ASCII without the Unicode flag
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Smb/Curl.Extended.Protocol.Smb.UnitLibrary/SmbSessionSetupRequest.cs]
requirement: none
created: 2026-12-22
completed: 2026-12-23
---
# BL-7113 — smb sends a user or domain outside ASCII without the Unicode flag

## Goal

An smb session setup with a user or domain outside ASCII reaches a Unicode server as written.

## Context

Found while doing BL-7034 (ADR-1745), which covers share and file names only. Read in the code, not measured: `SmbSessionSetupRequest` sends the user and domain as UTF-8 bytes in a message without `SMB_FLAGS2_UNICODE`, so a server reads them in its OEM code page. No server was asked.

## Acceptance criteria

- [x] A unit test pins that a user and domain outside ASCII, sent to a server offering `CAP_UNICODE`, are laid out as MS-CIFS lays out a Unicode SMB_COM_SESSION_SETUP_ANDX, and that ASCII credentials put the same bytes on the wire as before.

## Notes

Done by session lane 7 (ADR-1768). The session setup is flagged Unicode, declares CAP_UNICODE and sends all four strings as UTF-16LE after one pad byte; ASCII credentials and servers without CAP_UNICODE get the bytes as before. Laid out from MS-CIFS; no server was asked.

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: eff49d31.
- 2026-12-23: Doing -> Done. CI run 51272434169 passed on Windows, Linux and quality; macOS tests are skipped
