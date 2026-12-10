---
id: BL-6578
title: Fix fitness finding STD-386: a NUL byte in a mail or FTP server's response line prints Nul byte; curl 8.23.0 prints NUL byte
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpSessionMessages.cs, Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapSessionMessages.cs, Original/Protocols/Pop3/Curl.Original.Protocol.Pop3.UnitLibrary/Pop3SessionMessages.cs, Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary/FtpTransferMessages.cs, Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitTests/FitnessStd386Tests.cs, Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitTests/FitnessStd386Tests.cs, Original/Protocols/Pop3/Curl.Original.Protocol.Pop3.UnitTests/FitnessStd386Tests.cs, Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitTests/FitnessStd386Tests.cs]
requirement: none
created: 2026-12-09
completed: 2026-12-09
---
# BL-6578 — Fix fitness finding STD-386: a NUL byte in a mail or FTP server's response line prints Nul byte; curl 8.23.0 prints NUL byte

## Goal

STD-386 from the outside fitness review of 2026-12-08T2149 no longer reproduces: a NUL byte in a mail or FTP server's response line prints Nul byte; curl 8.23.0 prints NUL byte. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-08T2149 (finding `STD-386`), run against commit `d0dfcd3bfe` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low (message text) · **Confidence:** Confirmed (IMAP, POP3, SMTP, twice each; byo-curl 8.23.0 agrees with System32) · **Area:** IMAP, POP3, SMTP (and FTP by source)
- **Mock:** a TCP server that sends a greeting holding a NUL byte, then waits: `220 mo\x00ck\r\n` (SMTP), `* OK hel\x00lo\r\n` (IMAP), `+OK hel\x00lo\r\n` (POP3).
- **Repro:** `curl -sS --mail-rcpt c@d smtp://127.0.0.1:<p>/h`; `curl -sS -u u:p imap://127.0.0.1:<p>/`; `curl -sS -u u:p pop3://127.0.0.1:<p>/`
- **Expected (System32 curl 8.23.0):** `curl: (8) NUL byte in server response line`, exit 8.
- **Actual (.NET):** `curl: (8) Nul byte in server response line`, exit 8. The port's own copy of curl's `lib/pingpong.c` (`Conformance/.../Original/lib/pingpong.c:305`) already says "NUL byte"; same kind of change as the fixed STD-352.
- **Likely location:** `Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpSessionMessages.cs:52` (`NulByteInResponseLine`), `Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapSessionMessages.cs:47` (`NulByteInLine`), `Original/Protocols/Pop3/Curl.Original.Protocol.Pop3.UnitLibrary/Pop3SessionMessages.cs:46`, `Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary/FtpTransferMessages.cs:46`, and the unit tests that pin the old text.
- **Acceptance check:** each repro prints `curl: (8) NUL byte in server response line` and exits 8.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] each repro prints `curl: (8) NUL byte in server response line` and exits 8.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitTests/FitnessStd386Tests.cs`, `Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitTests/FitnessStd386Tests.cs`, `Original/Protocols/Pop3/Curl.Original.Protocol.Pop3.UnitTests/FitnessStd386Tests.cs`, `Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitTests/FitnessStd386Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-09: Created.
- 2026-12-09: Backlog -> Doing. Criteria at claim: e4ec78c2 e76cfbfd 06ae493a efc6e1b7.
- 2026-12-09: Doing -> Done. NUL byte text fixed in SMTP, IMAP, POP3, FTP messages and tests
