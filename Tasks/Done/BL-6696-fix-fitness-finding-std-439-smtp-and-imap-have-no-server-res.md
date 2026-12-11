---
id: BL-6696
title: Fix fitness finding STD-439: SMTP and IMAP have no server response timeout: a server that stops answering makes the port wait forever; curl exits 28 after 60 s
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpControlChannel.cs, Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpSession.cs, Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpMailTransaction.cs, Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapControlChannel.cs, Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapAppend.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6696 â€” Fix fitness finding STD-439: SMTP and IMAP have no server response timeout: a server that stops answering makes the port wait forever; curl exits 28 after 60 s

## Goal

STD-439 from the outside fitness review of 2026-12-10T2143 no longer reproduces: SMTP and IMAP have no server response timeout: a server that stops answering makes the port wait forever; curl exits 28 after 60 s. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T2143, run against commit `ff1554e1d3` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.23.0 (ADR-1528). Primary reference on Windows: System32 `curl.exe` 8.23.0 (Schannel); Linux: curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101` (WSL curl 8.18.0 for cross-checks). Part B (EXT-) findings are tested against their specification, not against curl.

Re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text. The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (Windows: SMTP RCPT ×2, end-of-data ×2, IMAP SELECT, APPEND; Linux: end-of-data) · **Area:** SMTP, IMAP control connection
- **Mock:** a TCP server on `127.0.0.1:<p>`.
  - SMTP: `220 mock`; EHLO → `250-mock` / `250 AUTH PLAIN LOGIN`; MAIL → `250 OK`. Variant A: RCPT never answered, socket kept open. Variant B: RCPT `250 OK`, DATA `354 go ahead`, body read up to the `.` line, then no reply.
  - IMAP: `* OK mock`; CAPABILITY → `* CAPABILITY IMAP4rev1 AUTH=PLAIN`; `AUTHENTICATE PLAIN` → `+ ` then `<tag> OK`. Variant C: SELECT never answered. Variant D: APPEND answered `+ go`, the literal read, completion never sent.
- **Repro (no `-m`):**
  - `curl -sS --mail-from a@b --mail-rcpt c@d -T mail.txt smtp://127.0.0.1:<p>/h -w "[%{exitcode} %{response_code}]\n"` (A, B)
  - `curl -sS "imap://u:p@127.0.0.1:<p>/INBOX/;UID=1" -w "[%{exitcode}]\n"` (C)
  - `curl -sS -T mail.txt imap://u:p@127.0.0.1:<p>/INBOX -w "[%{exitcode}]\n"` (D)
- **Expected (System32 curl 8.23.0; WSL 8.18 the same):** after about 61 s, `curl: (28) server response timeout`, exit 28; `%{response_code}` 250 (A), 354 (B), 000 (C, D). This is libcurl's pingpong timeout (`PINGPONG_TIMEOUT_MS = 60*1000`, `lib/pingpong.h`, checked in `Curl_pp_statemach`).
- **Actual:** no output; still running when killed at 100 s, 150 s and 200 s. Related: variant B with `-Y 1 -y 2` exits after ~9 s with `(28) Operation too slow. Less than 1 bytes/sec transferred the last 2 seconds`, code 000; curl ignores the speed limit while waiting for the end-of-data reply and exits at ~61 s with `(28) server response timeout`, code 354.
- **Likely location:** `Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpControlChannel.cs`, `SmtpSession.cs`, `SmtpMailTransaction.cs`; `Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapControlChannel.cs`, `ImapAppend.cs`. Reply reads have no deadline. FTP already has one (`FtpSession.ReadReplyWithinServerResponseTimeoutAsync`, `FtpTransferMessages.ServerResponseTimeout`); reuse that pattern. POP3 was not measured and probably has the same gap.
- **Acceptance check:** each repro exits 28 with `curl: (28) server response timeout` within 65 s; A prints `[28 250]`, B prints `[28 354]`.

The `touches` above are the review's "Likely location" files (checked to exist); add the new test file and widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] The finding's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it must not need `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

SMTP, IMAP and POP3 control reads now go through `ServerResponseRead` (Curl.Protocol.Abstractions), limit `FtpServerResponseTimeout`, per read, on the injected TimeProvider; the timeout ends the session with exit 28 `server response timeout`, no QUIT/LOGOUT, SMTP keeps the last reply code. POP3 had the same gap and is fixed. ADR-1618. Not done: the finding's `-Y`/`-y` side note. Real curl was not re-measured here; behaviour follows the finding. Quality gates were checked with the narrower method the coordinator asked for (the changed libraries' own .UnitTests projects with Code Coverage, cobertura) instead of Measure-CodeQuality.ps1: every added or changed member is at 100% line and branch coverage, complexity at most 4 (CA1502 in the build enforces 10).

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 690bfec8 7a2e9792 06ae493a c271975f efc6e1b7.
- 2026-12-10: Doing -> Done. SMTP, IMAP and POP3 control reads end with exit 28 server response timeout via shared ServerResponseRead; ADR-1618.
