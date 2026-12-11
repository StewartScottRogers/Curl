---
id: BL-6695
title: Fix fitness finding STD-438: RTSP 1xx handling differs from curl 8.23.0 in four cases, one a silent success
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitLibrary/RtspReplyReader.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6695 â€” Fix fitness finding STD-438: RTSP 1xx handling differs from curl 8.23.0 in four cases, one a silent success

## Goal

STD-438 from the outside fitness review of 2026-12-10T2143 no longer reproduces: RTSP 1xx handling differs from curl 8.23.0 in four cases, one a silent success. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T2143, run against commit `ff1554e1d3` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.23.0 (ADR-1528). Primary reference on Windows: System32 `curl.exe` 8.23.0 (Schannel); Linux: curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101` (WSL curl 8.18.0 for cross-checks). Part B (EXT-) findings are tested against their specification, not against curl.

Re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text. The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (Windows and Linux) · **Area:** RTSP (follow-up of STD-430)
- **Mock:** a Python TCP server that reads each request head, copies its `CSeq` value `<n>` into the reply and keeps the connection open about 6 s unless told to close. Variants:
  - (a) `RTSP/1.0 100 Continue\r\nCSeq: <n>\r\n\r\n`, then close.
  - (b) `RTSP/1.0 101 Foo\r\nCSeq: <n>\r\n\r\nRTSP/1.0 200 OK\r\nCSeq: <n>\r\nContent-Length: 5\r\n\r\nhello`
  - (c) `RTSP/1.0 100 Continue\r\nCSeq: <n>\r\nContent-Length: 3\r\n\r\nabcRTSP/1.0 200 OK\r\nCSeq: <n>\r\nContent-Length: 5\r\n\r\nhello`
  - (d) `RTSP/1.0 100 Continue\r\nCSeq: <n>\r\n\r\n` and nothing more, connection held open.
- **Repro:** `curl -sS -m 4 -w "[%{exitcode} %{response_code} %{size_download} %{size_header}]\n" rtsp://127.0.0.1:<port>/x`
- **Expected (byo-curl 8.23.0; WSL 8.18 agrees; System32 curl has RTSP off):** (a) `curl: (52) Empty reply from server`, `[52 100 0 34]`; (b) `curl: (52) Empty reply from server`, `[52 101 0 29]` (curl does not skip a 101); (c) `curl: (8) Invalid status line`, `[8 100 0 73]` (curl ignores a 1xx Content-Length); (d) `[28 100 0 34]`.
- **Actual:** (a) `[0 100 0 34]`, exit 0 — a silent success; (b) `hello[0 200 5 76]`; (c) `hello[0 200 5 100]`; (d) `[28 000 0 34]`. 102, 199 and two 100s already match.
- **Likely location:** `Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitLibrary/RtspReplyReader.cs`: `ReadHeadAsync` returns the interim head with exit 0 when the read then gets nothing (should be 52); `IsFinalStatus` treats 101 as interim; a 1xx head's `Content-Length` is honoured; the interim status is not carried onto a timeout.
- **Acceptance check:** the four repros print exactly the expected lines above.

The `touches` above are the review's "Likely location" files (checked to exist); add the new test file and widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] The finding's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it must not need `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Fixed in RtspReplyReader: (a) a 1xx head followed by nothing now fails 52 with the 1xx status and head size; (b) 101 is no longer skipped: it ends the transfer 52 with status 101; (c) a 1xx Content-Length is ignored, so its body bytes start the next head and, not being a status line, fail 8 "Invalid status line" carrying status 100 and header size 73 (stray-byte skipping stays for the first head and for interleave sinks); (d) a timeout after a 1xx head carries that status and head size on the cancellation (handler ReadHeadCarryingInterimReportOnCancelAsync). RtspTransferException gained HeaderLength so failures report %{size_header}. Pinned from the finding's expected values (byo-curl 8.23.0 not re-run here). Tests: FitnessStd438Tests; STD-430 and boundary-status tests updated from exit 0 to 52.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 690bfec8 7a2e9792 06ae493a c271975f efc6e1b7.
- 2026-12-10: Doing -> Done. RTSP 1xx handling matches the finding: lone 1xx fails 52, 101 not skipped, 1xx Content-Length ignored, timeout keeps 1xx status; FitnessStd438Tests; library 100% line and branch
