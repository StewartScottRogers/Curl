---
id: BL-6580
title: Fix fitness finding STD-388: IMAP -T together with -X uploads and exits 0; curl never sends the message and times out (fix or record the deviation in an ADR)
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapAppend.cs, Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitTests/FitnessStd388Tests.cs]
requirement: none
created: 2026-12-09
completed: 2026-12-09
---
# BL-6580 — Fix fitness finding STD-388: IMAP -T together with -X uploads and exits 0; curl never sends the message and times out (fix or record the deviation in an ADR)

## Goal

STD-388 from the outside fitness review of 2026-12-08T2149 no longer reproduces: IMAP -T together with -X uploads and exits 0; curl never sends the message and times out (fix or record the deviation in an ADR). Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-08T2149 (finding `STD-388`), run against commit `d0dfcd3bfe` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Dovecot 2.4.5 twice, a mock, WSL 8.18 and byo-curl 8.23.0) · **Area:** IMAP APPEND
- **Server:** `dovecot/dovecot:2.4.5` with `USER_PASSWORD=pass` (user `alice`), after `curl -u alice:pass -X 'CREATE xbox' imap://127.0.0.1:<p>/`.
- **Repro:** `curl -m 8 -sS -u alice:pass -T m1.eml -X FOO imap://127.0.0.1:<p>/xbox -w "%{exitcode} up=%{size_upload}\n"` (also with `-X APPEND`), then `curl -sS -u alice:pass -X 'STATUS xbox (MESSAGES)' imap://127.0.0.1:<p>/`.
- **Expected (System32 8.23.0, Git 8.22, WSL 8.18, byo-curl 8.23.0):** `APPEND xbox (\Seen) {43}` is sent; curl does not act on the server's `+` reply, so `curl: (28) Operation timed out after 8003 milliseconds with 0 bytes received`, `28 up=0`, and the message count does not change.
- **Actual (.NET):** the literal is sent, then LOGOUT; `0 up=43`; the message is stored (the count goes up by one).
- **Note:** this is a curl bug (it ignores `+` when a custom request is set). The port's `Documentation/Reviews/Curl-Gap-Report-2026-10-25.md` calls it "REF itself hangs; a REF fault", but no ADR records the deviation. Recording it in an ADR, as ADR-1549 did for STD-321, is an acceptable fix.
- **Likely location:** `Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapAppend.cs`.
- **Acceptance check:** an ADR records the deviation; or, if the port is made to match, the repro exits 28 with `up=0` and the count does not change.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] an ADR records the deviation; or, if the port is made to match, the repro exits 28 with `up=0` and the count does not change.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitTests/FitnessStd388Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Decided to keep the existing behaviour (the upload ignores -X and stores the message) and recorded the deviation in ADR-1588. No product code changed; FitnessStd388Tests pins -X FOO and -X APPEND. The old Gap report is a dated review and was left as written. Not verified against live curl or Dovecot (the finding's measurements were taken as given).

## Log

- 2026-12-09: Created.
- 2026-12-09: Backlog -> Doing. Criteria at claim: 322c8a63 6576a961 06ae493a efc6e1b7.
- 2026-12-09: Doing -> Done. Deviation recorded in ADR-1588: -T ignores -X and appends; pinned by FitnessStd388Tests (lane pushed it, the Done move was lost)
