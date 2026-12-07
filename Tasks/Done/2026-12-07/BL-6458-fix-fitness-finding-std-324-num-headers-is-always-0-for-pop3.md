---
id: BL-6458
title: Fix fitness finding STD-324: `%{num_headers}` is always 0 for POP3 and SMTP
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Pop3/Curl.Original.Protocol.Pop3.UnitLibrary, Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary]
requirement: none
created: 2026-12-05
completed: 2026-12-06
---
# BL-6458 — Fix fitness finding STD-324: `%{num_headers}` is always 0 for POP3 and SMTP

## Goal

STD-324 from the outside fitness review of 2026-12-05T1410 no longer reproduces: `%{num_headers}` is always 0 for POP3 and SMTP. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-05T1410 (finding `STD-324`), run against commit `5742d1e64c` (v0.4.0-preview.10) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Probable (2 runs; curl's counting rule is inferred, not confirmed) · **Area:** POP3 and SMTP write-out
- **Observation:** System32 curl 8.23.0 prints `1` for a Dovecot `pop3://…/` LIST and for an Exim SMTP send, and `0` for Cyrus POP3 and a mock SMTP server. The port always prints 0. curl appears to count one server reply line containing a colon (Dovecot's `+OK 4 messages:`, Exim's greeting with a timestamp).
- **Repro:** `curl-port -s -o NUL -u alice:pass pop3://127.0.0.1:<dovecot-pop3>/ -w "%{num_headers}\n"` (`dovecot/dovecot:2.4.5`, `USER_PASSWORD=pass`)
- **Expected (System32 curl 8.23.0):** `1`
- **Actual:** `0`
- **Likely location:** the POP3 and SMTP handlers never feed reply lines to the header counter used by `%{num_headers}`. Confirm the rule against curl's `Curl_headers_push` before fixing.
- **Acceptance check:** the repro prints `1`, and a Cyrus POP3 LIST still prints `0`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the repro prints `1`, and a Cyrus POP3 LIST still prints `0`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): the fixed library's own `.UnitTests` project (it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: neither the POP3 nor the SMTP handler fed any reply line to the report, so `%{num_headers}` was always 0. Measured with System32 curl 8.23.0 against `Record-CurlExchange.ps1 -Pop3` and `-Smtp` (rebuilt in PowerShell, no Python): curl counts every server status line holding a colon (a POP3 greeting, `LIST`, a failed reply; SMTP greeting, every `EHLO` continuation, `MAIL`, `RCPT`, `VRFY`, a refusal), plus `CAPA` lines holding a colon; it does not count a multi-line body (`LIST` body, `RETR`), the reply to `QUIT`, or lines with no colon. Greeting plus `LIST` colons printed 2; SMTP greeting, `MAIL` and `DATA` done colons printed 3. Fix: `Pop3ControlChannel` and `SmtpControlChannel` record such lines until `QUIT`, the handlers put them on the report as `PseudoHeaders` (as FTP does, BL-5470), failures included. Tests: `FitnessStd324Tests` in both `.UnitTests` projects. Not verified: Dovecot, Exim and Cyrus servers themselves (no Docker here), only the mock replies the finding describes.

## Log

- 2026-12-05: Created.
- 2026-12-06: Backlog -> Doing. Criteria at claim: 6a033509 16b9eb36 06ae493a efc6e1b7.
- 2026-12-06: Doing -> Done. POP3 and SMTP reports count colon-bearing reply lines for num_headers, as curl 8.23.0 does
