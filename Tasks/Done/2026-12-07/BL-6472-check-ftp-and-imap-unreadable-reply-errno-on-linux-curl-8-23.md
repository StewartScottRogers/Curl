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
completed: 2026-12-06
---
# BL-6472 — Check FTP and IMAP unreadable-reply errno on Linux (curl 8.23.0 says 115, SMTP now matches)

## Goal

FTP and IMAP say `response reading failed (errno: N)` with N the platform curl 8.23.0 prints (0 on Windows, 115 on Linux), as SMTP does since BL-6456.

## Context

BL-6456 measured curl 8.23.0 on Linux (byo-curl image, PowerShell mock closing the connection) saying `errno: 115`, Windows `errno: 0`; SMTP now picks it by platform (`SmtpSessionMessages.ResponseReadingFailedWithErrno`). `FtpTransferMessages` and `ImapSessionMessages` still hard-code `errno: 0`. Measure each protocol on Linux first; a protocol where curl differs keeps its own answer.

## Acceptance criteria

- [x] Measured curl 8.23.0 on Linux and Windows for an FTP and an IMAP reply cut off; the result is in Notes.
- [x] FTP and IMAP print the measured errno per platform, each pinned by a focused unit test with [OSCondition] where it differs.
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Cause: `FtpTransferMessages.ResponseReadingFailed` and `ImapSessionMessages.ResponseReadingFailed` were consts with `errno: 0`.
- Measured (PowerShell mock on the host that sends the greeting, reads one command, then closes): curl 8.23.0 on Linux (`i81b4u/byo-curl:8.23.0-2026120101`, host.docker.internal) says `response reading failed (errno: 115)` for `ftp://` (after `USER anonymous`, exit 56) and for `imap://` (after `A001 CAPABILITY`, exit 56); System32 curl 8.23.0 on Windows says `errno: 0` for both, exit 56. Same as SMTP, so both now use the SMTP per-platform approach (0 Windows, 115 Linux, 36 macOS; macOS not measured).
- Fixed in both libraries with `ResponseReadingFailedWithErrno`; the existing tests that hard-coded `errno: 0` now read the message property so they pass on every platform; new `Bl6472ResponseReadingErrnoTests` in each `.UnitTests` project pin each platform (`[OSCondition]` for the property).
- Not verified: macOS errno 36; FTP paths other than the control connection closing after `USER` (all three use the one message).
- Found, not fixed here: POP3 (`Pop3SessionMessages`) has the same hard-coded `errno: 0`.

## Log

- 2026-12-06: Created.
- 2026-12-06: Backlog -> Doing. Criteria at claim: 4106f780 cefaebce efc6e1b7.
- 2026-12-06: Doing -> Done. FTP and IMAP say errno 115 on Linux, 0 on Windows, as measured with curl 8.23.0
