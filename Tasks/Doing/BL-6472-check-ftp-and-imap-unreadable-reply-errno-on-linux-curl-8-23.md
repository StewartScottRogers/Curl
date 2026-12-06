---
id: BL-6472
title: Check FTP and IMAP unreadable-reply errno on Linux (curl 8.23.0 says 115, SMTP now matches)
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary/FtpTransferMessages.cs, Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapSessionMessages.cs]
requirement: none
created: 2026-12-06
completed:
---
# BL-6472 — Check FTP and IMAP unreadable-reply errno on Linux (curl 8.23.0 says 115, SMTP now matches)

## Goal

FTP and IMAP say `response reading failed (errno: N)` with N the platform curl 8.23.0 prints (0 on Windows, 115 on Linux), as SMTP does since BL-6456.

## Context

BL-6456 measured curl 8.23.0 on Linux (byo-curl image, PowerShell mock closing the connection) saying `errno: 115`, Windows `errno: 0`; SMTP now picks it by platform (`SmtpSessionMessages.ResponseReadingFailedWithErrno`). `FtpTransferMessages` and `ImapSessionMessages` still hard-code `errno: 0`. Measure each protocol on Linux first; a protocol where curl differs keeps its own answer.

## Acceptance criteria

- [ ] Measured curl 8.23.0 on Linux and Windows for an FTP and an IMAP reply cut off; the result is in Notes.
- [ ] FTP and IMAP print the measured errno per platform, each pinned by a focused unit test with [OSCondition] where it differs.
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-06: Created.
- 2026-12-06: Backlog -> Doing. Criteria at claim: 4106f780 cefaebce efc6e1b7.
