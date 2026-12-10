---
id: BL-6641
title: Fix fitness finding STD-413: IMAP FETCH literal cut by a TCP reset exits 18; curl exits 56
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapSession.cs, Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapControlChannel.cs, Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitTests/FitnessStd413Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6641 â€” Fix fitness finding STD-413: IMAP FETCH literal cut by a TCP reset exits 18; curl exits 56

## Goal

STD-413 from the outside fitness review of 2026-12-10T1200 no longer reproduces: IMAP FETCH literal cut by a TCP reset exits 18; curl exits 56. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `STD-413`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, winget curl 8.18.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows 3 runs, Linux 1) · **Area:** IMAP · **Platforms:** Windows, Linux
- **Mock:** `* OK mock`, CAPABILITY `* CAPABILITY IMAP4rev1`, LOGIN and SELECT OK; to `UID FETCH` sends `* 1 FETCH (BODY[] {50}\r\nhello`, waits 0.3 s, then resets.
- **Repro:** `curl -sS -m 10 "imap://u:p@127.0.0.1:<p>/INBOX/;UID=1" -w "\n[%{exitcode}]\n"`
- **Expected** (System32 curl 8.23.0): `hello`, then `curl: (56) Recv failure: Connection was reset`, exit 56.
- **Actual:** `hello`, then `curl: (18) end of response with 45 bytes missing`, exit 18. A FIN at the same point gives 18 in both, correctly.
- **Likely location:** the IMAP literal reader in `Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapSession.cs` / `ImapControlChannel.cs` treats the reset `IOException` as end of stream.
- **Acceptance check:** the repro exits 56 with `Recv failure: Connection was reset`; the FIN variant still exits 18.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the repro exits 56 with `Recv failure: Connection was reset`; the FIN variant still exits 18.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitTests/FitnessStd413Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: ImapControlChannel.TryReadAsync swallowed every IOException as 0 bytes, so a reset inside a FETCH literal read like a clean close (exit 18).
Fix: the channel keeps the failure (LastReadFailure); ImapSession.CopyLiteralAsync ends an empty piece with a failure with exit 56 and Recv failure text (CurlSocketErrorText, else "Failure when receiving data from the peer"), bytes already written kept. A clean close still exits 18.
Test: FitnessStd413Tests (reset per OS, no-errno text, clean close exit 18); ScriptedConnection fake gained ReadFailure.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: c5353026 97cdf5bf 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. FETCH literal cut by a reset exits 56 with Recv failure; clean close still 18
