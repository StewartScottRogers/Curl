---
id: BL-6643
title: Fix fitness finding STD-415: after a mail reply holding a NUL byte (after the greeting), curl 8.23.0 sends QUIT or LOGOUT; the port closes without it
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpControlChannel.cs, Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpCommandTransfer.cs, Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapSession.cs, Original/Protocols/Pop3/Curl.Original.Protocol.Pop3.UnitLibrary/Pop3Session.cs, Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitTests/FitnessStd415Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6643 â€” Fix fitness finding STD-415: after a mail reply holding a NUL byte (after the greeting), curl 8.23.0 sends QUIT or LOGOUT; the port closes without it

## Goal

STD-415 from the outside fitness review of 2026-12-10T1200 no longer reproduces: after a mail reply holding a NUL byte (after the greeting), curl 8.23.0 sends QUIT or LOGOUT; the port closes without it. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `STD-415`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, winget curl 8.18.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows 2 runs) · **Area:** SMTP, IMAP, POP3 · **Platforms:** Windows (the Linux reference 8.18 has no NUL check)
- **Mocks** (logging the commands they receive): SMTP `MAIL` answered `250 o\x00k` (or `-X FOO` answered `250 a\x00b`, or end-of-data `250 o\x00k`); IMAP `-X FOO` answered `* FOO a\x00b` (or SELECT `* 1 EXI\x00STS`, or a tagged `O\x00K` after a literal); POP3 RETR status `+OK a\x00b`.
- **Repro:** `curl -sS --mail-from a@b --mail-rcpt c@d -T mail.txt smtp://127.0.0.1:<p>/h`; `curl -sS -X FOO imap://u:p@127.0.0.1:<p>/`; `curl -sS pop3://u:p@127.0.0.1:<p>/1`
- **Expected** (System32 curl 8.23.0): exit 8 `NUL byte in server response line`, and the mock logs a final `QUIT` (SMTP, POP3) or `A00n LOGOUT` (IMAP).
- **Actual:** exit 8 with the same text, but no QUIT or LOGOUT is sent.
- **Likely location:** `SmtpControlChannel.cs` (`SmtpNulByteInReplyException` path) and `SmtpCommandTransfer.cs:35`, whose comment says "a reply line holding a NUL byte exit 8, none with QUIT" (measured on 8.21; 8.23.0 sends it); the NUL paths in `ImapSession.cs` and `Pop3Session.cs`.
- **Acceptance check:** each mock's log ends with `QUIT` or `LOGOUT`, still with exit 8.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] each mock's log ends with `QUIT` or `LOGOUT`, still with exit 8.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitTests/FitnessStd415Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: the SMTP, IMAP and POP3 sessions turned a NUL byte in a reply into exit 8 and closed with no QUIT or LOGOUT; curl 8.23.0 sends it once the connect phase is over (a NUL in the greeting, EHLO/CAPA or login still sends nothing, as before).
Fix: SmtpControlChannel.QuitAfterNulByteAsync, called from SmtpCommandTransfer and SmtpMailTransaction; ImapSession logs out for a NUL ImapWeirdResponseException once connectPhaseDone; Pop3Session sends QUIT when IsOpen. The exit code and text are unchanged.
Test: FitnessStd415Tests in the Smtp, Imap and Pop3 UnitTests projects; the existing NUL tests that pinned no QUIT/LOGOUT after the connect phase now pin it.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: c6f07a2a 48f9895e 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. QUIT/LOGOUT now sent after a NUL byte in a mail reply past the connect phase
