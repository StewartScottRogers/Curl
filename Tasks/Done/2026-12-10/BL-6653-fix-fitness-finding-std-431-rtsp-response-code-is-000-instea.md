---
id: BL-6653
title: Fix fitness finding STD-431: RTSP %{response_code} is 000 instead of the parsed status when Content-Length is invalid
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitLibrary/RtspReplyHeadParser.cs, Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitTests/FitnessStd431Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6653 â€” Fix fitness finding STD-431: RTSP %{response_code} is 000 instead of the parsed status when Content-Length is invalid

## Goal

STD-431 from the outside fitness review of 2026-12-10T1200 no longer reproduces: RTSP %{response_code} is 000 instead of the parsed status when Content-Length is invalid. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `STD-431`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, winget curl 8.18.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed · **Area:** RTSP · **Platforms:** Windows, Linux
- **Mock:** replies `RTSP/1.0 200 OK\r\nCSeq: <n>\r\nContent-Length: -1\r\n\r\n`.
- **Repro:** `curl -sS -m 4 -w "[%{exitcode} %{response_code}]\n" rtsp://127.0.0.1:<port>/x`
- **Expected** (byo-curl 8.23.0): exit 8, `[8 200]`. **Actual:** same exit and stderr, `[8 000]`.
- **Likely location:** `RtspReplyHeadParser.cs` / `RtspReplyReader.ReadHeadAsync` (Original/Protocols/Rtsp): pass the status code on when the head is rejected for its Content-Length.
- **Acceptance check:** the repro prints `[8 200]`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the repro prints `[8 200]`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitTests/FitnessStd431Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: a head refused by the parser (invalid Content-Length) threw RtspTransferException before any RtspReplyHead existed, so the handler's failure had no report and %{response_code} was 000. Fix: RtspReplyReader.AcceptLine stamps the parsed status on the exception when the status line was already accepted; ExchangeAsync's catch attaches a report with that ResponseCode. Test: FitnessStd431Tests.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 5c18e622 3b5dd1ab 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. RTSP refused head keeps parsed status as response_code; FitnessStd431Tests
