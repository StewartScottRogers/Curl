---
id: BL-6473
title: Check POP3 unreadable-reply errno on Linux (curl 8.23.0 says 115 for SMTP, FTP and IMAP)
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Pop3/Curl.Original.Protocol.Pop3.UnitLibrary/Pop3SessionMessages.cs]
requirement: none
created: 2026-12-06
completed: 2026-12-06
---
# BL-6473 — Check POP3 unreadable-reply errno on Linux (curl 8.23.0 says 115 for SMTP, FTP and IMAP)

## Goal

POP3 says `response reading failed (errno: N)` with N the platform curl 8.23.0 prints (0 on Windows, 115 on Linux), as SMTP, FTP and IMAP do (BL-6456, BL-6472).

## Context

BL-6472 measured curl 8.23.0 saying `errno: 115` on Linux for FTP and IMAP, `errno: 0` on Windows. `Pop3SessionMessages` still hard-codes `errno: 0`, as do the POP3 tests. Measure POP3 on Linux first (byo-curl image `i81b4u/byo-curl:8.23.0-2026120101`, a PowerShell mock closing after the first command); reuse `ResponseReadingFailedWithErrno` from `FtpTransferMessages`.

## Acceptance criteria

- [x] Measured curl 8.23.0 on Linux and Windows for a POP3 reply cut off; the result is in Notes.
- [x] POP3 prints the measured errno per platform, pinned by a focused unit test with [OSCondition] where it differs; existing POP3 tests no longer hard-code `errno: 0`.
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Cause: `Pop3SessionMessages.ResponseReadingFailed` was a const with `errno: 0`.
- Measured (PowerShell mock on the host: `+OK` greeting, reads one command, closes): curl 8.23.0 on Linux (`i81b4u/byo-curl:8.23.0-2026120101`, host.docker.internal) says `response reading failed (errno: 115)`, exit 56; System32 curl 8.23.0 on Windows says `errno: 0`, exit 56.
- Fixed with `ResponseReadingFailedWithErrno` (0 Windows, 115 Linux, 36 macOS) as in FTP and IMAP; existing POP3 tests read the message property; new `Bl6473ResponseReadingErrnoTests` pins each platform.
- Not verified: macOS errno 36; POP3 paths other than the connection closing after the first command.

## Log

- 2026-12-06: Created.
- 2026-12-06: Backlog -> Doing. Criteria at claim: f6cd6d37 f3c11bf8 efc6e1b7.
- 2026-12-06: Doing -> Done. POP3 says errno 115 on Linux and 0 on Windows, as curl 8.23.0 does
