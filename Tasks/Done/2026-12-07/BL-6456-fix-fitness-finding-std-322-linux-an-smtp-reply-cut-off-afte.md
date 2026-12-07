---
id: BL-6456
title: Fix fitness finding STD-322: Linux: an SMTP reply cut off after the end-of-data mark says `(errno: 0)` where curl says `(errno: 115)`
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpMailTransaction.cs, Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitTests/FitnessStd322Tests.cs]
requirement: none
created: 2026-12-05
completed: 2026-12-06
---
# BL-6456 — Fix fitness finding STD-322: Linux: an SMTP reply cut off after the end-of-data mark says `(errno: 0)` where curl says `(errno: 115)`

## Goal

STD-322 from the outside fitness review of 2026-12-05T1410 no longer reproduces: Linux: an SMTP reply cut off after the end-of-data mark says `(errno: 0)` where curl says `(errno: 115)`. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-05T1410 (finding `STD-322`), run against commit `5742d1e64c` (v0.4.0-preview.10) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (2 runs; byo-curl 8.23.0 and WSL 8.18 agree) · **Area:** SMTP error text, Linux build only (Windows matches with `errno: 0`)
- **Mock:** greets `220 mock ready`; answers EHLO with `250-mock` / `250 8BITMIME`; answers DATA with `354 go`, reads lines up to `.`, then closes without replying; every other command gets `250 ok`.
- **Repro (Linux):** `curl-port -sS --mail-from a@b --mail-rcpt c@d -T mail.txt smtp://127.0.0.1:<port>/c -w "[%{response_code} %{exitcode}]"`
- **Expected:** `curl: (56) response reading failed (errno: 115)` and `[354 56]`.
- **Actual:** `curl: (56) response reading failed (errno: 0)` and `[354 56]`.
- **Likely location:** the end-of-data reply read in `Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpMailTransaction.cs`, which formats the errno. curl reports the socket's last errno (EINPROGRESS, left from the non-blocking connect).
- **Acceptance check:** the Linux repro prints `(errno: 115)`; Windows still prints `(errno: 0)`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the Linux repro prints `(errno: 115)`; Windows still prints `(errno: 0)`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitTests/FitnessStd322Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: constant errno 0 (ADR-0976); measured curl 8.23.0 Linux = 115 at every stage, Windows = 0. Fix: platform-chosen errno (Win 0, Linux 115, macOS 36 unmeasured). Not verified: Curl binary on Linux. FTP/IMAP share the same text (follow-up filed).

## Log

- 2026-12-05: Created.
- 2026-12-06: Backlog -> Doing. Criteria at claim: d4225904 2caa9261 06ae493a efc6e1b7.
- 2026-12-06: Doing -> Done. SMTP unreadable-reply errno is 115 on Linux, 0 on Windows, as curl 8.23.0
