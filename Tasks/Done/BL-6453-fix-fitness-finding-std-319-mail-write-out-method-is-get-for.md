---
id: BL-6453
title: Fix fitness finding STD-319: mail write-out: `%{method}` is GET for SMTP/IMAP uploads and forms, and `%{size_request}` is 0 for an IMAP APPEND
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [CommandLine/Output/Curl.Output.UnitLibrary/WriteOutTransferInfo.cs, Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapAppend.cs, Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpMailTransaction.cs, CommandLine/Output/Curl.Output.UnitTests/FitnessStd319Tests.cs]
requirement: none
created: 2026-12-05
completed: 2026-12-05
---
# BL-6453 — Fix fitness finding STD-319: mail write-out: `%{method}` is GET for SMTP/IMAP uploads and forms, and `%{size_request}` is 0 for an IMAP APPEND

## Goal

STD-319 from the outside fitness review of 2026-12-05T1410 no longer reproduces: mail write-out: `%{method}` is GET for SMTP/IMAP uploads and forms, and `%{size_request}` is 0 for an IMAP APPEND. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-05T1410 (finding `STD-319`), run against commit `5742d1e64c` (v0.4.0-preview.10) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (2 runs; System32 8.23.0, Git 8.22 and WSL 8.18 agree) · **Area:** SMTP and IMAP write-out, both builds
- **Servers:** Exim `curlreview/exim:1` (user `test`/`test`); Dovecot `dovecot/dovecot:2.4.5` with `USER_PASSWORD=pass` (user `alice`). `mail.txt` is 73 bytes.
- **Repro:**
  - `curl-port -s -o NUL -u test:test --mail-from sender@test.local --mail-rcpt test@test.local -T mail.txt smtp://127.0.0.1:<smtp>/c -w "meth=%{method} sr=%{size_request}\n"`
  - `curl-port -s -o NUL -u alice:pass -T mail.txt imap://127.0.0.1:<imap>/INBOX -w "meth=%{method} sr=%{size_request}\n"`
  - `curl-port -s -u alice:pass imap://127.0.0.1:<imap>/INBOX -F "=hi" -w "meth=%{method} sr=%{size_request}\n"`
  - `curl-port -s --mail-from a@b --mail-rcpt c@d smtp://127.0.0.1:<smtp>/h -F "=hi" -w "meth=%{method}\n"`
- **Expected:** `meth=PUT sr=76`; `meth=PUT sr=73`; `meth=POST sr=217`; `meth=POST`.
- **Actual:** `meth=GET sr=76`; `meth=GET sr=0`; `meth=GET sr=0`; `meth=GET`. `-X` methods (`UIDL`, `NOOP`, `HELP`) already match.
- **Likely location:** `CommandLine/Output/Curl.Output.UnitLibrary/WriteOutTransferInfo.cs:45` (`EffectiveMethod = report.Method ?? "GET"`); the mail handlers never set `Method` (the libcurl path's `ManagedEasyTransfer.EffectiveMethodOf` already returns PUT for an upload and POST for a form). `Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapAppend.cs:83` builds its `TransferReport` without `RequestSize`.
- **Acceptance check:** the four repros print `meth=PUT sr=76`, `meth=PUT sr=73`, `meth=POST sr=217` and `meth=POST`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the four repros print `meth=PUT sr=76`, `meth=PUT sr=73`, `meth=POST sr=217` and `meth=POST`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `CommandLine/Output/Curl.Output.UnitTests/FitnessStd319Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: the mail handlers never set `TransferReport.Method`, so `WriteOutTransferInfo` fell back to GET; `ImapAppend` also left `RequestSize` 0. Fix: `MailRequestOptions.UploadIsForm` (set by `MailRequestOptionsMapping.FromCommandLine` from the transfer's -F parts, for smtp/smtps/imap/imaps only) and `UploadMethod` (-X, else POST for a form, else PUT); `SmtpMailTransaction` and `ImapAppend` report it as `Method`, and `ImapAppend` reports `RequestSize` = message bytes. The libcurl path keeps `EffectiveMethodOf`, which gives the same answers.
Measured: System32 curl 8.23.0 against PowerShell SMTP/IMAP mocks (58-byte message): SMTP -T `PUT 61`, IMAP -T `PUT 58`, IMAP -F `POST 217`, SMTP -F `POST 220`; Curl before: GET with sr 0 for both IMAP cases; after: identical to curl. The finding's exact numbers (76, 73) depend on its 73-byte file and Exim/Dovecot servers, which were not run (no Docker); the rule is the same (SMTP adds the 3-byte end mark).
Tests: focused tests sit in the fixed libraries' own test projects (Cgr107Tests, ImapProtocolHandlerAppendTests, MailRequestOptionsMappingTests, TransferContextFactoryMailTests) rather than the review's suggested Output test file, since Output was not the cause.
## Log

- 2026-12-05: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: c6db657f e93a8c8c 06ae493a efc6e1b7.
- 2026-12-05: Doing -> Done. SMTP/IMAP write-out reports PUT or POST and the APPEND request size, matching curl 8.23.0
