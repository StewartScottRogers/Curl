---
id: BL-6642
title: Fix fitness finding STD-414: a reset on a mail control connection prints "response reading failed (errno: 0)" and loses %{response_code}; curl prints "Recv failure: Connection was reset"
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpSessionMessages.cs, Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapSessionMessages.cs, Original/Protocols/Pop3/Curl.Original.Protocol.Pop3.UnitLibrary/Pop3SessionMessages.cs, Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitTests/FitnessStd414Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6642 â€” Fix fitness finding STD-414: a reset on a mail control connection prints "response reading failed (errno: 0)" and loses %{response_code}; curl prints "Recv failure: Connection was reset"

## Goal

STD-414 from the outside fitness review of 2026-12-10T1200 no longer reproduces: a reset on a mail control connection prints "response reading failed (errno: 0)" and loses %{response_code}; curl prints "Recv failure: Connection was reset". Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `STD-414`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, winget curl 8.18.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low (message text) · **Confidence:** Confirmed · **Area:** SMTP, IMAP, POP3 · **Platforms:** Windows, Linux
- **Mocks:** a greeting that is just a reset; IMAP reset on LOGIN; POP3 reset on CAPA; SMTP reset on EHLO, after `354`, or on VRFY.
- **Repro:** `curl -sS -m 10 imap://u:p@127.0.0.1:<p>/` and `curl -sS -m 10 --mail-from a@b --mail-rcpt c@d -T mail.txt smtp://127.0.0.1:<p>/h -w "[%{exitcode} %{response_code}]\n"`
- **Expected** (System32 curl 8.23.0): `curl: (56) Recv failure: Connection was reset` (Linux: `Connection reset by peer`); the SMTP reset on EHLO prints `[56 220]`.
- **Actual:** `curl: (56) response reading failed (errno: 0)` on Windows, `(errno: 115)` on Linux; the SMTP EHLO reset prints `[56 000]`. A NUL byte in the EHLO reply also gives `000` where curl gives `220`.
- **Likely location:** `SmtpSessionMessages.cs:33`, `ImapSessionMessages.cs:34`, `Pop3SessionMessages.cs:33` (`response reading failed (errno: …)`): map a `SocketException` with `ConnectionReset` to curl's `Recv failure: <OS text>`, and keep the greeting's code in `%{response_code}`.
- **Acceptance check:** each repro prints `curl: (56) Recv failure: Connection was reset` (Linux: `Connection reset by peer`); the SMTP EHLO case prints `[56 220]`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] each repro prints `curl: (56) Recv failure: Connection was reset` (Linux: `Connection reset by peer`); the SMTP EHLO case prints `[56 220]`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitTests/FitnessStd414Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: the SMTP, IMAP and POP3 control channels swallowed the IOException of a failed read as end of stream, so the missing-reply exceptions always printed 'response reading failed (errno: N)'; and the SMTP session's catch dropped the report, so %{response_code} was 000.
Fix: SmtpControlChannel gained LastReadFailure (IMAP and POP3 already kept it); SmtpReplyMissingException, ImapResponseMissingException and Pop3ReplyMissingException take the failure and word it through <Protocol>SessionMessages.ResponseMissing (CurlSocketErrorText.ReceiveFailure, else the old errno text for a clean close or a failure with no socket error); the SMTP session's catch reports channel.LastReplyCode (220 after the greeting).
Test: FitnessStd414Tests in the Smtp, Imap and Pop3 UnitTests projects (reset per OS, response code kept, no-socket-error and clean-close texts); SMTP fake ScriptedConnection gained ReadFailure; existing clean-close SMTP tests now expect the last reply's code.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 84d037d8 bbdbcd19 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. mail control-connection reset exits 56 with Recv failure and keeps the response code
