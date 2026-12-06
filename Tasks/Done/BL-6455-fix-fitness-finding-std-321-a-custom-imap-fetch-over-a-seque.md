---
id: BL-6455
title: Fix fitness finding STD-321: a custom IMAP `FETCH` over a sequence range prints the FETCH lines; curl 8.23.0 prints nothing
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapListedResponses.cs, Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitTests/FitnessStd321Tests.cs]
requirement: none
created: 2026-12-05
completed: 2026-12-05
---
# BL-6455 — Fix fitness finding STD-321: a custom IMAP `FETCH` over a sequence range prints the FETCH lines; curl 8.23.0 prints nothing

## Goal

STD-321 from the outside fitness review of 2026-12-05T1410 no longer reproduces: a custom IMAP `FETCH` over a sequence range prints the FETCH lines; curl 8.23.0 prints nothing. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-05T1410 (finding `STD-321`), run against commit `5742d1e64c` (v0.4.0-preview.10) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows 2 runs, Linux 1; System32 8.23.0, byo-curl 8.23.0 and Git 8.22 agree; WSL curl 8.18 prints the lines) · **Area:** IMAP `-X`, both builds. This looks like an upstream curl regression in 8.22; matching 8.23.0 or recording a deliberate deviation are both acceptable fixes.
- **Server:** Dovecot 2.4.5 (`dovecot/dovecot:2.4.5`, `USER_PASSWORD=pass`) with at least 2 messages in INBOX.
- **Repro:** `curl-port -sS -u alice:pass imap://127.0.0.1:<imap>/INBOX -X "FETCH 1:2 FLAGS"` (also `"FETCH 1,2 FLAGS"`, `"FETCH 1:1 FLAGS"`, `"UID FETCH 1:* FLAGS"`)
- **Expected (curl 8.23.0):** empty stdout, exit 0, for every sequence set containing `:` or `,`. A single number (`FETCH 1 FLAGS`) or `FETCH *` prints the line.
- **Actual:** prints `* 1 FETCH (FLAGS (\Seen))` and `* 2 FETCH (FLAGS (\Seen))`, exit 0.
- **Likely location:** `Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapListedResponses.cs` (`CustomWanted`) and `ImapSession.SendCustomCommandAsync`.
- **Acceptance check:** the repro prints nothing and exits 0 while `-X "FETCH 1 FLAGS"` still prints `* 1 FETCH (FLAGS (\Seen))`; or a documented deviation entry exists.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the repro prints nothing and exits 0 while `-X "FETCH 1 FLAGS"` still prints `* 1 FETCH (FLAGS (\Seen))`; or a documented deviation entry exists.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitTests/FitnessStd321Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: curl 8.23.0 `imap_state_listsearch_resp` skips every untagged response, writing none, when `is_custom_fetch_listing` holds: `-X` is `FETCH`, or `UID FETCH`, whose first parameter is digits (possibly none, not ending the command) then `:` or `,`. Curl wrote them. Fixed in `ImapListedResponses.CustomWanted`. Read from curl-8_23_0 lib/imap.c. Measured on System32 curl 8.23.0 against `Record-CurlExchange.ps1 -Imap`: `FETCH 1:2`, `1,2`, `UID FETCH 1:*`, `fetch :1`, `FETCH 1:` print nothing; `FETCH 1`, `FETCH *`, `UID FETCH 1` print the lines. Not verified: Dovecot, Linux. Superseded by BL-6475 / ADR-1549: Curl deliberately deviates from 8.23.0 and prints these lines again.

## Log

- 2026-12-05: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 2ddca671 3b8f4c1e 06ae493a efc6e1b7.
- 2026-12-05: Doing -> Done. A custom FETCH or UID FETCH over a sequence set with : or , writes nothing, as curl 8.23.0
