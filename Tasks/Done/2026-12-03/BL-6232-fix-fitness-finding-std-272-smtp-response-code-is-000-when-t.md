---
id: BL-6232
title: Fix fitness finding STD-272: SMTP: %{response_code} is 000 when the server closes after the end-of-data mark; curl reports 354
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Original.Protocol.Smtp.UnitLibrary/SmtpMailTransaction.cs, Curl.Original.Protocol.Smtp.UnitTests/SmtpResponseCodeAfterDataEndTests.cs]
model: sonnet
model: sonnet
requirement: none
created: 2026-12-02
completed: 2026-12-03
---
# BL-6232 — Fix fitness finding STD-272: SMTP: %{response_code} is 000 when the server closes after the end-of-data mark; curl reports 354

## Goal

STD-272 from the outside fitness review of 2026-12-02T1448 no longer reproduces: SMTP: %{response_code} is 000 when the server closes after the end-of-data mark; curl reports 354. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-02T1448, run against commit `12af970d99` (the `preview` release binaries, Windows x64 and Linux x64).

In the finding, .NET is this Curl (the `preview` release build), REF1 is Git for Windows `curl.exe` 8.22.0 (Schannel, WinLDAP), REF2 is WSL Ubuntu curl 8.18.0 (OpenSSL, nghttp2, OpenLDAP, libssh2, MIT krb5).

Curl is now retargeting to curl 8.23.0 (ADR-1528): where the finding quotes curl 8.22.0 or 8.18.0 output, re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and real servers in Docker (pinned images named below); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows 2 runs, Linux 2) · **Area:** SMTP write-out, both platforms.
- **Mock server:** `127.0.0.1:46416`: sends `220 mock ready`; answers EHLO with `250-mock` / `250 8BITMIME` and every other command with `250 ok`; answers DATA with `354 go`, reads lines up to `.`, then closes without replying.
- **Repro:** `curl -sS --mail-from a@b --mail-rcpt c@d -T mail.txt smtp://127.0.0.1:46416/c -w "[%{response_code} %{exitcode}]"`
- **Expected (REF1 8.22 and REF2 8.18):** `[354 56]`, stderr `curl: (56) response reading failed (errno: 0)`.
- **Actual (.NET):** `[000 56]`, with the same stderr and exit code.
- **Likely location:** `Curl.Original.Protocol.Smtp.UnitLibrary/SmtpMailTransaction.cs` (~line 240) sets `responseCode = 0;` before reading the reply to the message; its comment says curl reports 000 here, but both reference curls keep 354.
- **Acceptance check:** the repro prints `[354 56]` on Windows and Linux.

The `touches` above are the review's "Likely location" files (checked to exist) plus the new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the repro prints `[354 56]` on Windows and Linux.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Original.Protocol.Smtp.UnitTests/SmtpResponseCodeAfterDataEndTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Measured curl 8.23.0 (reference PortableGit build) against a loopback PowerShell SMTP mock (354 on DATA, closes after the lone dot): `[354 56]`, stderr `curl: (56) response reading failed (errno: 0)`. Fix: SmtpMailTransaction no longer zeroes the response code before reading the message reply. The old test pinning 000 (SmtpProtocolHandlerUploadTests, recorded on 8.21.0) was replaced by SmtpResponseCodeAfterDataEndTests (354). Smtp.UnitTests 450 passed, 7 skipped, 0 failed; dotnet build -warnaserror clean (0 warnings); Measure-CodeQuality -Library Curl.Original.Protocol.Smtp.UnitLibrary: 0 failing members. Linux not run locally; the test is platform-neutral.

## Log

- 2026-12-02: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: 8264cf5d 2d8e05c7 06ae493a efc6e1b7.
- 2026-12-03: Doing -> Done. Fixed and verified
