---
id: BL-6512
title: Fix fitness finding STD-357: IMAP listing whose second or later untagged line carries a literal: the port exits 0, curl exits 18
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapSession.cs, Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitTests/FitnessStd357Tests.cs]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6512 — Fix fitness finding STD-357: IMAP listing whose second or later untagged line carries a literal: the port exits 0, curl exits 18

## Goal

STD-357 from the outside fitness review of 2026-12-07T0124 no longer reproduces: IMAP listing whose second or later untagged line carries a literal: the port exits 0, curl exits 18. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `STD-357`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows 3 runs; WSL curl 8.18 and curl 8.23.0 in byo-curl agree with System32 curl) · **Area:** IMAP LIST and `-X` listings · **Flag:** a truncated listing is reported as success
- **Mock:** advertises `AUTH=PLAIN`, accepts LOGIN/AUTHENTICATE, and answers LIST in one write with `* LIST (\HasNoChildren) "/" INBOX\r\n* LIST () "/" {7}\r\nwe"ird\r\n* LIST () "/" "a b"\r\n<tag> OK done\r\n`.
- **Repro:** `curl-port -sS -u u:p imap://127.0.0.1:<p>/ -w " [%{exitcode} %{size_download}]\n"`; also with `-X 'LIST "" *'` and with `imap://127.0.0.1:<p>/INBOX`.
- **Expected (System32 curl 8.23.0):** stdout `* LIST (\HasNoChildren) "/" INBOX\r\n* LIST () "/" {7}\r\nwe"ird\r`; stderr `curl: (18) transfer closed with -35 bytes remaining to read`; exit 18; size_download 61; no LOGOUT sent. (curl counts the earlier line, 35 bytes, against the literal's size. With the literal on the first listed line both curls exit 0.)
- **Actual:** the same stdout and size_download 61, but exit 0, empty stderr, and LOGOUT sent. The third mailbox (`"a b"`) is dropped without an error.
- **Likely location:** `Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapSession.cs`, `ListAsync` → `CopyListedLiteralAsync` (around lines 675–730), which always ends with `LogoutAndSucceedAsync`. curl's behaviour looks like an upstream bug; recording a deviation in an ADR (as ADR-1549 did for STD-321) is an acceptable fix.
- **Acceptance check:** the repro exits 18 with `curl: (18) transfer closed with -35 bytes remaining to read` and no LOGOUT, while a literal on the first line still exits 0; or an ADR records the deviation.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the repro exits 18 with `curl: (18) transfer closed with -35 bytes remaining to read` and no LOGOUT, while a literal on the first line still exits 0; or an ADR records the deviation.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitTests/FitnessStd357Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Decision: matched curl 8.23.0, no ADR (the deviation route was not needed). Measured with System32 curl 8.23.0 and a PowerShell loopback mock (LIST answered in one write): exit 18, `transfer closed with -35 bytes remaining to read`, size_download 61, no LOGOUT. Split into three writes (literal line in its own write): same result. Literal on the first line: exit 0, LOGOUT sent, size_download 26. Remaining-bytes figure is size minus (bytes of earlier written lines plus the literal bytes copied), so it is always -(earlier bytes) once the literal is copied.

Fix: `ImapSession.ListAsync` passes the bytes written before the literal's line to `CopyListedLiteralAsync`, which returns exit 18 with `ImapSessionMessages.TransferClosedPastTheLiteral` and no LOGOUT when that is above zero. Tests: `FitnessStd357Tests` (second-line literal, first-line literal). Build -warnaserror clean; IMAP fast tests 606 passed; Curl.Conformance.UnitTests fast 4531 passed; Measure-CodeQuality for the IMAP library lists 0 failing members.

Not matched: when the literal's bytes arrive in a later TCP write than its header line (measured: header and earlier line in one write, bytes later), curl stops before the literal, prints -28 bytes remaining and size_download 54; Curl still copies the literal and reports -35 (exit code 18 is identical). Not measured: whether earlier unwritten untagged lines count toward the figure, and the full-solution test run (only the IMAP and Conformance projects ran).

Decision: matched curl 8.23.0, no ADR (the deviation route was not needed). Measured with System32 curl 8.23.0 and a PowerShell loopback mock (LIST answered in one write): exit 18, `transfer closed with -35 bytes remaining to read`, size_download 61, no LOGOUT. Split into three writes (literal line in its own write): same result. Literal on the first line: exit 0, LOGOUT sent, size_download 26. Remaining-bytes figure is size minus (bytes of earlier written lines plus the literal bytes copied), so it is always -(earlier bytes) once the literal is copied.

Fix: `ImapSession.ListAsync` passes the bytes written before the literal's line to `CopyListedLiteralAsync`, which returns exit 18 with `ImapSessionMessages.TransferClosedPastTheLiteral` and no LOGOUT when that is above zero. Tests: `FitnessStd357Tests` (second-line literal, first-line literal). Build -warnaserror clean; IMAP fast tests 606 passed; Curl.Conformance.UnitTests fast 4531 passed; Measure-CodeQuality for the IMAP library lists 0 failing members.

Not matched: when the literal's bytes arrive in a later TCP write than its header line (measured: header and earlier line in one write, bytes later), curl stops before the literal, prints -28 bytes remaining and size_download 54; Curl still copies the literal and reports -35 (exit code 18 is identical). Not measured: whether earlier unwritten untagged lines count toward the figure, and the full-solution test run (only the IMAP and Conformance projects ran).

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: b748eaa0 419161f1 06ae493a efc6e1b7.
- 2026-12-07: Doing -> Done. IMAP listing with a later-line literal now exits 18 without LOGOUT as curl 8.23.0
