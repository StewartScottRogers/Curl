---
id: BL-6644
title: Fix fitness finding STD-416: IMAP -X custom command answered with a + continuation fails with exit 8; curl ignores the continuation
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapSession.cs, Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapResponse.cs, Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitTests/FitnessStd416Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6644 â€” Fix fitness finding STD-416: IMAP -X custom command answered with a + continuation fails with exit 8; curl ignores the continuation

## Goal

STD-416 from the outside fitness review of 2026-12-10T1200 no longer reproduces: IMAP -X custom command answered with a + continuation fails with exit 8; curl ignores the continuation. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `STD-416`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, winget curl 8.18.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed · **Area:** IMAP custom requests · **Platforms:** Windows
- **Repro** (Dovecot 2.4.5, user `u`, password `pass`):
  - `curl -sS -m 5 -X IDLE "imap://u:pass@127.0.0.1:<p>/INBOX" -w "[%{exitcode}]\n"`
  - `curl -sS -m 5 -X "APPEND INBOX {5}" "imap://u:pass@127.0.0.1:<p>/" -w "[%{exitcode}]\n"`
  - Mock: after LOGIN, `A003 FOO` is answered `+ more please\r\nA003 OK\r\n`; `curl -sS -X FOO imap://u:p@127.0.0.1:<p>/`
- **Expected** (curl 8.23.0, which ignores continuations when a custom request is set: `imap_endofresp` checks `!imap->custom`): Dovecot `curl: (28) Operation timed out after 5xxx milliseconds…`, exit 28; mock exit 0, then LOGOUT.
- **Actual:** `curl: (8) Unexpected continuation response`, exit 8, in all three, and no LOGOUT.
- **Likely location:** `Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapSession.cs` / `ImapResponse.cs` (`ImapSessionMessages.UnexpectedContinuation`) on the custom-request path. Ignore `+` when `-X` is set, or record the deviation in an ADR as ADR-1588 did.
- **Acceptance check:** the mock repro exits 0 and sends LOGOUT and the Dovecot `-X IDLE` repro exits 28; or an ADR records the deviation.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the mock repro exits 0 and sends LOGOUT and the Dovecot `-X IDLE` repro exits 28; or an ADR records the deviation.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitTests/FitnessStd416Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: ImapControlChannel.ReadUntaggedAsync threw UnexpectedContinuation (exit 8) for any + line, including while a custom -X request waits; curl ignores it there (imap_endofresp checks !imap->custom). Fix: ReadUntaggedAsync/ListAsync take ignoresContinuation, true only for the -X path; LIST and SEARCH still exit 8. Test: FitnessStd416Tests (2 tests).

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: e164b713 d619c6a7 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. IMAP -X ignores + continuation like curl
