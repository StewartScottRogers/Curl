---
id: BL-6454
title: Fix fitness finding STD-320: `%{num_certs}` is 0 for imaps, pop3s, smtps and mail STARTTLS
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapProtocolHandler.cs, Original/Protocols/Pop3/Curl.Original.Protocol.Pop3.UnitLibrary/Pop3ProtocolHandler.cs, Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpMailTransaction.cs, Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpCommandTransfer.cs, Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitTests/FitnessStd320Tests.cs]
requirement: none
created: 2026-12-05
completed:
---
# BL-6454 — Fix fitness finding STD-320: `%{num_certs}` is 0 for imaps, pop3s, smtps and mail STARTTLS

## Goal

STD-320 from the outside fitness review of 2026-12-05T1410 no longer reproduces: `%{num_certs}` is 0 for imaps, pop3s, smtps and mail STARTTLS. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-05T1410 (finding `STD-320`), run against commit `5742d1e64c` (v0.4.0-preview.10) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows 2 runs, Linux 1; Git 8.22 and WSL 8.18 agree) · **Area:** mail TLS write-out, both builds
- **Servers:** Cyrus `curlreview/cyrus:1` (imap 143, imaps 993, pop3s 995; user `test`/`test`); Exim `curlreview/exim:1` (smtps 465, submission 587).
- **Repro:**
  - `curl-port -s -o NUL -k -u test:test "imaps://127.0.0.1:<imaps>/INBOX/;UID=1" -w "%{num_certs}\n"`
  - `curl-port -s -o NUL -k -u test:test "pop3s://127.0.0.1:<pop3s>/1" -w "%{num_certs}\n"`
  - `curl-port -s -o NUL -k --ssl-reqd -u test:test "imap://127.0.0.1:<imap>/INBOX/;UID=1" -w "%{num_certs}\n"`
  - `curl-port -s -o NUL -k -u test:test --mail-from sender@test.local --mail-rcpt test@test.local -T mail.txt smtps://127.0.0.1:<smtps>/c -w "%{num_certs}\n"`, and the same with `--ssl-reqd smtp://127.0.0.1:<submission>/c`
- **Expected:** `1` in every case (the self-signed chain).
- **Actual:** `0` in every case; HTTPS in the same build reports the right count.
- **Likely location:** the mail handlers build their `TransferReport` without `ConnectResult.PeerCertificates`: `ImapProtocolHandler.cs` (about line 355), `Pop3ProtocolHandler.cs` (about line 236), `SmtpMailTransaction.cs` / `SmtpCommandTransfer.cs`; the STARTTLS upgrade's certificates are needed too.
- **Acceptance check:** every repro prints `1`, and `%{certs}` is not empty.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [ ] every repro prints `1`, and `%{certs}` is not empty.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitTests/FitnessStd320Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-05: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 3e71baac 2cb75a82 06ae493a efc6e1b7.
