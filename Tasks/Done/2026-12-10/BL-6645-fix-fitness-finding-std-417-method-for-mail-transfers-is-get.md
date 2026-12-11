---
id: BL-6645
title: Fix fitness finding STD-417: %{method} for mail transfers is GET with -d or -I, and wrong for failures before the transfer starts
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/CurlCommandRunner.WriteOut.cs, Hosts/Curl/Curl.Console.UnitTests/FitnessStd417Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6645 â€” Fix fitness finding STD-417: %{method} for mail transfers is GET with -d or -I, and wrong for failures before the transfer starts

## Goal

STD-417 from the outside fitness review of 2026-12-10T1200 no longer reproduces: %{method} for mail transfers is GET with -d or -I, and wrong for failures before the transfer starts. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `STD-417`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, winget curl 8.18.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed · **Area:** write-out, IMAP, POP3, SMTP · **Platforms:** Windows
- **Repro:**
  - `curl -sS -d x "imap://u:pass@127.0.0.1:<p>/INBOX/;UID=1" -w "%{method}\n"` (Dovecot); `curl -sS -d x pop3://u:pass@127.0.0.1:<p>/1 -w "%{method}\n"`
  - `curl -sS -I pop3://u:pass@127.0.0.1:<p>/1 -w "%{method}\n"`; `curl -sS -I smtp://127.0.0.1:<p>/h -w "%{method}\n"` (Exim)
  - `curl -s -T nonexist.eml smtp://127.0.0.1:1/h -w "%{method}/%{exitcode}\n"`
  - `curl -s -F "=<nonexist" smtp://127.0.0.1:1/h -w "%{method}/%{exitcode}\n"`
  - `curl -s -F "=(;type=multipart/alternative" -F "=)" smtp://127.0.0.1:1/h -w "%{method}/%{exitcode}\n"`
- **Expected** (System32 curl 8.23.0): `POST`, `POST`, `HEAD`, `HEAD`, `GET/26`, `GET/26`, `POST/7`.
- **Actual:** `GET`, `GET`, `GET`, `GET`, `PUT/26`, `POST/26`, `GET/7`. Mail failures after connecting (SMTP 535, 550; IMAP APPEND `NO`) also print `GET` where curl prints `PUT`.
- **Likely location:** `Hosts/Curl/Curl.Console/CurlCommandRunner.WriteOut.cs`, `ReportWriteOutInfo` / `RequestMethodOf`: the mail handlers' reports carry `Method = "GET"` even for `-d`, `-I` and `-T`, so the options fallback never runs; a transfer the tool abandons before it starts (unreadable `-T` or `-F` file) should report `GET`. (The HTTP side is STD-387 and STD-391.)
- **Acceptance check:** the commands print `POST`, `POST`, `HEAD`, `HEAD`, `GET/26`, `GET/26`, `POST/7`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the commands print `POST`, `POST`, `HEAD`, `HEAD`, `GET/26`, `GET/26`, `POST/7`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Hosts/Curl/Curl.Console.UnitTests/FitnessStd417Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: a mail transfer's report names no Method for -d or -I (only uploads carry one), so on success the easy handle's own answer (GET) was printed; EasyEffectiveMethodOf only consulted the options for a failed transfer. Fix: CurlCommandRunner.EasyEffectiveMethodOf takes FailedRequestMethodOf (the options' method, STD-387/391 rules) whenever the report names no method, success included. Failures (exit 7, 26) already followed that rule. Test: FitnessStd417Tests (12 cases over smtp, imap, pop3, success and failure); STD-387 and STD-391 tests green; Curl.Console.UnitTests 3751 passed.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 0976007f 36e1322f 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. mail %{method} takes the options' method when the report names none
