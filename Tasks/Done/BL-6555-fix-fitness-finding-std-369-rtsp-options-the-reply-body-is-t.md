---
id: BL-6555
title: Fix fitness finding STD-369: RTSP OPTIONS *: the reply body is thrown away, and a reply cut short by a closed connection exits 0 where curl 8.23.0 exits 18
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitLibrary/RtspRequestPlan.cs, Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitLibrary/RtspReplyReader.cs, Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitLibrary/RtspProtocolHandler.cs, Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitTests/FitnessStd369Tests.cs]
requirement: none
created: 2026-12-09
completed: 2026-12-09
---
# BL-6555 — Fix fitness finding STD-369: RTSP OPTIONS *: the reply body is thrown away, and a reply cut short by a closed connection exits 0 where curl 8.23.0 exits 18

## Goal

STD-369 from the outside fitness review of 2026-12-08T2149 no longer reproduces: RTSP OPTIONS *: the reply body is thrown away, and a reply cut short by a closed connection exits 0 where curl 8.23.0 exits 18. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-08T2149 (finding `STD-369`), run against commit `d0dfcd3bfe` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium (a short reply is reported as success, body dropped) · **Confidence:** Confirmed (Windows 2 runs, Linux 1) · **Area:** RTSP
- **Version note:** curl 8.18, 8.21 and 8.22 behave like the port; the change came with 8.23.0, the port's target (byo-curl 8.23.0; Debian curl 8.24.0-rc2 agrees). System32 curl has RTSP off at runtime, so byo-curl 8.23.0 is the reference.
- **Mocks** (each answers after reading one request):
  - (a) `RTSP/1.0 200 OK\r\nCSeq: 1\r\nContent-Length: 5\r\n\r\nhello`, connection kept open;
  - (b) `RTSP/1.0 200 OK\r\nCSeq: 1\r\nContent-Length: 50\r\n\r\nshort`, then the TCP connection closes;
  - (c) the same as (b) but the connection stays open.
- **Repro:** `curl -sS -m 3 rtsp://127.0.0.1:<port>/x -o o.bin -w "[%{exitcode} %{size_download} %{response_code}]\n"` against each mock.
- **Expected (curl 8.23.0, byo-curl) and actual (.NET):**

| Case | curl 8.23.0 | .NET |
| --- | --- | --- |
| (a) complete | `[0 5 200]`, `o.bin` = `hello` | `[0 0 200]`, `o.bin` empty |
| (b) closed | `curl: (18) transfer closed with 45 bytes remaining to read`, `[18 5 200]`, `o.bin` = `short` | `[0 0 200]`, `o.bin` empty |
| (c) held | `curl: (28) Operation timed out after 3001 milliseconds with 5 out of 50 bytes received`, `[28 5 200]`, `o.bin` = `short` | same message and exit 28, but `[28 5 000]` and no `o.bin` |

  With `-i`, both write headers and body.
- **Likely location:** `Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitLibrary/RtspRequestPlan.cs`, `WritesReplyBody` (`!IsToolTransfer && …`; its comment says the tool's `OPTIONS *` reads and discards the body, BL-2789, BL-6293, ADR-0169 — 8.22 behaviour). The early-EOF check belongs in `RtspReplyReader.ReadBodyAsync`; the response code on timeout is set in `RtspProtocolHandler.cs`.
- **Acceptance check:** (a) `[0 5 200]` and `o.bin` = `hello`; (b) exit 18 with `transfer closed with 45 bytes remaining to read` and `o.bin` = `short`; (c) `[28 5 200]` and `o.bin` = `short`. Alternatively, an ADR records keeping 8.22's behaviour as a deviation.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] (a) `[0 5 200]` and `o.bin` = `hello`; (b) exit 18 with `transfer closed with 45 bytes remaining to read` and `o.bin` = `short`; (c) `[28 5 200]` and `o.bin` = `short`. Alternatively, an ADR records keeping 8.22's behaviour as a deviation.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitTests/FitnessStd369Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: `WritesReplyBody` excluded the tool's `OPTIONS *` (8.22 behaviour), a short body counted as success, and a `-m` cancel left no report. Fix: tool OPTIONS writes the body; a body closed short fails 18 `transfer closed with N bytes remaining to read` (CSeq mismatch 85 first); the reply report rides the cancellation so the response code survives a timeout. ADR-1563 supersedes ADR-0169, BL-2789 and BL-6293 for this. Tests: `FitnessStd369Tests` plus eight 8.22-pinning RTSP tests updated. Not verified: no real curl 8.23.0 run, upstream-case ratchet and Differential integration cases not rerun.

## Log

- 2026-12-09: Created.
- 2026-12-09: Backlog -> Doing. Criteria at claim: 1c206c60 68fdd1d7 06ae493a efc6e1b7.
- 2026-12-09: Doing -> Done. RTSP OPTIONS writes its body, short body fails 18, timeout keeps the response code (ADR-1563)
