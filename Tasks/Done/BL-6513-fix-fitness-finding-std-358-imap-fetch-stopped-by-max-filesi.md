---
id: BL-6513
title: Fix fitness finding STD-358: IMAP FETCH stopped by `--max-filesize` closes without LOGOUT; curl sends LOGOUT
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapSession.cs, Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitTests/FitnessStd358Tests.cs]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6513 — Fix fitness finding STD-358: IMAP FETCH stopped by `--max-filesize` closes without LOGOUT; curl sends LOGOUT

## Goal

STD-358 from the outside fitness review of 2026-12-07T0124 no longer reproduces: IMAP FETCH stopped by `--max-filesize` closes without LOGOUT; curl sends LOGOUT. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `STD-358`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows 1 run, Linux 2) · **Area:** IMAP connection shutdown
- **Mock:** answers `UID FETCH 1 BODY[]` in one write: `* 1 FETCH (UID 1 BODY[] {51}\r\nSubject: one\r\n\r\nline\r\n.\r\nA003 OK fake\r\nlone\rcr\nlf\r\n)\r\n<tag> OK done\r\n`.
- **Repro:** `curl-port -sS -u u:p --max-filesize 5 "imap://127.0.0.1:<p>/INBOX/;UID=1"`, then read the commands the server received.
- **Expected (System32 curl 8.23.0, WSL curl 8.18):** stdout `Subje`, `curl: (63) Exceeded the maximum allowed file size (5) with 5 bytes`, exit 63, and the client sends `A005 LOGOUT` before closing.
- **Actual:** the same stdout, stderr and exit, but no LOGOUT; the connection is dropped.
- **Likely location:** `ImapSession.cs`, `DownloadAsync` (around line 782): only `WeirdServerReply` goes through `LogoutIfBodyRefusedAsync`; `FilesizeExceeded` returns directly. Listings already send LOGOUT for both (around line 739).
- **Acceptance check:** the server log shows `A005 LOGOUT`; stdout `Subje` and exit 63 are unchanged.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the server log shows `A005 LOGOUT`; stdout `Subje` and exit 63 are unchanged.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitTests/FitnessStd358Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: `ImapSession.DownloadAsync` sent LOGOUT after a refused literal only for exit 8 (`-I`) and only while the peer was open; a `--max-filesize` cut (exit 63) returned directly. The 8.21.0-era test pinned "no LOGOUT" for it.

Measured 2026-12-07 with System32 curl 8.23.0 against a PowerShell loopback IMAP stand-in answering `UID FETCH` in one write (the finding's mock): stdout `Subje`, `curl: (63) Exceeded the maximum allowed file size (5) with 5 bytes`, exit 63, server saw `A001 CAPABILITY, A002 LOGIN u p, A003 SELECT INBOX, A004 UID FETCH 1 BODY[], A005 LOGOUT`. Curl before the fix sent no LOGOUT; after it (built Curl.Console) the same stdout/stderr/exit and the same five commands.

Fix: a `FilesizeExceeded` failure from the FETCH literal now goes through `LogoutIfBodyRefusedAsync` regardless of whether the response arrived in one segment (as listings already do). `-I` keeps its peer-closed condition (CGR-233). The old `ImapProtocolHandlerBodyLimitTests` UID FETCH test was updated to expect `A004 LOGOUT`; new `FitnessStd358Tests` pins the finding's case.

Not measured: curl's behaviour when the server has already closed the socket at the time of a max-filesize cut; the whole-solution test run (not a criterion beyond the IMAP test project).

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 40f78a4c 2f3cb87f 06ae493a efc6e1b7.
- 2026-12-07: Doing -> Done. IMAP FETCH cut by --max-filesize now sends LOGOUT as curl 8.23.0 does
