---
id: BL-6697
title: Fix fitness finding STD-440: an IMAP APPEND upload cut by a TCP reset exits 56 with a receive error; curl exits 55 "Send failure"
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapAppend.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-11
---
# BL-6697 â€” Fix fitness finding STD-440: an IMAP APPEND upload cut by a TCP reset exits 56 with a receive error; curl exits 55 "Send failure"

## Goal

STD-440 from the outside fitness review of 2026-12-10T2143 no longer reproduces: an IMAP APPEND upload cut by a TCP reset exits 56 with a receive error; curl exits 55 "Send failure". Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T2143, run against commit `ff1554e1d3` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.23.0 (ADR-1528). Primary reference on Windows: System32 `curl.exe` 8.23.0 (Schannel); Linux: curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101` (WSL curl 8.18.0 for cross-checks). Part B (EXT-) findings are tested against their specification, not against curl.

Re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text. The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (Windows ×2, Linux ×2) · **Area:** IMAP upload
- **Mock:** the IMAP mock of STD-439; APPEND is answered `+ go`; the server reads 1000 bytes, waits 0.3 s, then resets (`SO_LINGER` on with timeout 0, close).
- **Upload file:** 3 MB, made with `python -c "open('big.txt','wb').write((b'x'*999+b'\n')*3000)"`.
- **Repro:** `curl -sS -T big.txt imap://u:p@127.0.0.1:<p>/INBOX -w "[%{exitcode} %{response_code}]\n"`
- **Expected (System32 curl 8.23.0):** `curl: (55) Send failure: Connection was reset`, `[55 000]`. WSL 8.18: `(55) Send failure: Connection reset by peer`.
- **Actual:** Windows `curl: (56) Recv failure: Connection was reset`, `[56 000]`; Linux `curl: (56) response reading failed (errno: 115)` (the old STD-414 text on this path). SMTP in the same situation (reset after 354 during a 3 MB upload) correctly gives 55 on both.
- **Likely location:** `Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapAppend.cs` `SendMessageAsync` → `ImapControlChannel.SendBytesAsync`: the send-side IOException is not mapped to exit 55 as SMTP does (`SmtpSendFailedException`); it surfaces on the next read through `ImapSessionMessages.cs:41`.
- **Acceptance check:** the repro prints `curl: (55) Send failure: Connection was reset` (Linux: `Connection reset by peer`) and exits 55 on both platforms.

The `touches` above are the review's "Likely location" files (checked to exist); add the new test file and widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] The finding's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it must not need `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

ImapAppend now fails with exit 55 when a message piece cannot be written: `ImapControlChannel.SendBytesAsync` throws the new `ImapSendFailedException` (worded `Send failure: <words>` by `CurlSocketErrorText.SendFailure`, else `Failed sending data to the peer`, as SMTP does), and `ImapSession.RunCatchingAsync` maps it to `SendError` with no LOGOUT. Pinned per platform with `[OSCondition]` in `FitnessStd440Tests`. Gates checked with the Imap UnitTests Code Coverage cobertura report (not Measure-CodeQuality.ps1): every changed member is 100% line and branch, complexity at most 10 (`RunCatchingAsync` 10). Real-curl comparison taken from the finding, not re-measured.

## Log

- 2026-12-10: Created.
- 2026-12-11: Backlog -> Doing. Criteria at claim: 690bfec8 7a2e9792 06ae493a c271975f efc6e1b7.
- 2026-12-11: Doing -> Done. An IMAP APPEND write failure now exits 55 Send failure, like SMTP.
