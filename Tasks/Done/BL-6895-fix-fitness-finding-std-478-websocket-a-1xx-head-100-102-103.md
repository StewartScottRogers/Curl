---
id: BL-6895
title: Fix fitness finding STD-478: WebSocket: a 1xx head (100/102/103) before the 101 fails the upgrade with exit 22 "Refused WebSocket upgrade: 103"
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitLibrary/WsUpgradeResponseReader.cs, Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitLibrary/WsProtocolHandler.cs]
requirement: none
created: 2026-12-18
completed: 2026-12-18
---
# BL-6895 — Fix fitness finding STD-478: WebSocket: a 1xx head (100/102/103) before the 101 fails the upgrade with exit 22 "Refused WebSocket upgrade: 103"

## Goal

STD-478 from the outside fitness review of 2026-12-18T1524 no longer reproduces: WebSocket: a 1xx head (100/102/103) before the 101 fails the upgrade with exit 22 "Refused WebSocket upgrade: 103". Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-18T1524, run against commit `ba57f4cce5` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Primary reference on Windows: the official curl 8.24.0 for Windows build (`curl-8.24.0_1-win64-mingw`); Linux: curl 8.24.0 in `i81b4u/byo-curl:8.24.0-2026121601` and `curlimages/curl:8.24.0`; System32 curl 8.23.0 only as a secondary check. Part B (EXT-) findings are tested against their specification, not against curl.

Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first. If curl 8.24.0's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (Windows ×4, Linux ×1) · **Area:** ws upgrade · **Platform:** Windows, Linux
- **Server:** a WebSocket mock whose `/early1xx?code=N` sends `HTTP/1.1 N Info\r\nLocation: http://127.0.0.1:1/elsewhere\r\nLink: </a>\r\n\r\n`, then a valid `101 Switching Protocols` with the right `Sec-WebSocket-Accept`, then echoes frames.
- **Repro:** `curl -sS -m 6 "ws://127.0.0.1:P/early1xx?code=103" -o NUL -w "[%{http_code} %{exitcode}]\n"`; also `code=100`, `code=102`, and `-L -T up1mi.bin` (a 1 MiB file).
- **Expected (official curl 8.24.0 Windows, byo-curl 8.24.0; System32 8.23.0 too):** the 1xx is skipped and the 101 accepted: `[101 28]` at `-m` (the connection stays open). With `-T up1mi.bin` the 1 MiB echo comes back (`%{size_download}` 1048736).
- **Actual:** `curl: (22) Refused WebSocket upgrade: 103`, `[103 22]` (100 and 102 the same); nothing is uploaded.
- **Likely location:** `Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitLibrary/WsUpgradeResponseReader.cs` reads a single head, and `WsProtocolHandler.cs` (around line 535) refuses any status but 101. BL-6857 made 1xx heads skip `Location` but does not read on to the next head.
- **Acceptance check:** the repro prints `[101 28]`, and the `-T` variant writes the 1 MiB echo.

The `touches` above are the review's "Likely location" files (checked to exist); add the new test file and widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] The finding's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it must not need `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: WsUpgradeResponseReader returned the first head, so a 100/102/103 was refused with 22. Fix: it reads on past any 1xx head but 101 (InterimHeads, checked for refused header lines), the handler writes them to -D, -v and HeaderSize. Measured curl 8.24.0 (curlimages, Docker): 103+101 gives [101], -D both heads, size_header 169, num_headers 3 (final head only); 100+200 gives exit 22 Refused WebSocket upgrade: 200. Tests: WsInterimHeadTests (7). Ws.UnitTests 459 pass, LibTest 1563 pass, Measure-CodeQuality 0 failing. Platform-neutral.

## Log

- 2026-12-18: Created.
- 2026-12-18: Backlog -> Doing. Criteria at claim: 690bfec8 7a2e9792 06ae493a c271975f efc6e1b7.
- 2026-12-18: Doing -> Done. Reader reads past 1xx heads before the 101; -D, -v and size_header match curl 8.24.0; gates green
