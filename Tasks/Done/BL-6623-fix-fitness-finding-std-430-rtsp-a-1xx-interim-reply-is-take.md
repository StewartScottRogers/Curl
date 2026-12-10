---
id: BL-6623
title: Fix fitness finding STD-430: RTSP: a 1xx interim reply is taken as the final reply, so the real status and body are lost (exit 0)
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitLibrary/RtspProtocolHandler.cs, Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitTests/FitnessStd430Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6623 â€” Fix fitness finding STD-430: RTSP: a 1xx interim reply is taken as the final reply, so the real status and body are lost (exit 0)

## Goal

STD-430 from the outside fitness review of 2026-12-10T1200 no longer reproduces: RTSP: a 1xx interim reply is taken as the final reply, so the real status and body are lost (exit 0). Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `STD-430`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, winget curl 8.18.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium (silently wrong output) · **Confidence:** Confirmed (Windows 5 runs, Linux 2) · **Area:** RTSP · **Platforms:** Windows, Linux
- **Mock:** reads one request and replies `RTSP/1.0 100 Continue\r\nCSeq: <n>\r\n\r\nRTSP/1.0 200 OK\r\nCSeq: <n>\r\nContent-Length: 5\r\n\r\nhello` (`<n>` copied from the request), keeping the connection open 5 s.
- **Repro:** `curl -sS -m 4 -w "[%{exitcode} %{response_code} %{size_download}]\n" rtsp://127.0.0.1:<port>/x`; also with `-i`.
- **Expected** (curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`; WSL 8.18 agrees): `hello[0 200 5]`; with `-i` both header blocks (`100 Continue`, then `200 OK`).
- **Actual:** `[0 100 0]`, exit 0; the 200 head and `hello` are never read; with `-i` only the 100 block is printed.
- **Likely location:** `Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitLibrary/RtspProtocolHandler.cs` (~line 411) calls `RtspReplyReader.ReadHeadAsync` once, with no loop that skips 1xx heads as curl's header parser does.
- **Acceptance check:** the repro prints `hello[0 200 5]`; with `-i` the output has `RTSP/1.0 100 Continue` and `RTSP/1.0 200 OK` before the body.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the repro prints `hello[0 200 5]`; with `-i` the output has `RTSP/1.0 100 Continue` and `RTSP/1.0 200 OK` before the body.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitTests/FitnessStd430Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: RtspReplyReader.ReadHeadAsync returned the first head, so a 1xx interim reply was taken as final. Fix: ReadHeadAsync now loops over ReadOneHeadAsync; a 1xx head is shown (header output, -v), its leftover bytes are carried and the next head is read, with %{size_header} summing every head; a close after the interim reply keeps the interim status (as before). Test: FitnessStd430Tests.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 85cda2e4 9d38d352 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. RTSP reader skips 1xx interim heads; FitnessStd430Tests
