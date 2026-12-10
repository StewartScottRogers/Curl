---
id: BL-6654
title: Fix fitness finding STD-432: TELNET %{size_upload} and %{size_download} differ from curl on each platform
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Telnet/Curl.Original.Protocol.Telnet.UnitLibrary/TelnetProtocolHandler.cs, Original/Protocols/Telnet/Curl.Original.Protocol.Telnet.UnitTests/FitnessStd432Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6654 â€” Fix fitness finding STD-432: TELNET %{size_upload} and %{size_download} differ from curl on each platform

## Goal

STD-432 from the outside fitness review of 2026-12-10T1200 no longer reproduces: TELNET %{size_upload} and %{size_download} differ from curl on each platform. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `STD-432`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, winget curl 8.18.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed · **Area:** TELNET write-out · **Platforms:** Windows, Linux
- **Mocks:** "close" sends `hello\r\n`, reads until the client is silent for 2 s, then closes; "hold" sends `hello\r\n` and keeps reading for 10 s. Input `t.txt` = `ping\nexit\n` (10 bytes).
- **Repro:** `curl -sS -m <s> -T t.txt -w "[%{exitcode} %{size_download} %{size_upload}]\n" telnet://127.0.0.1:<port>` with `-m 5` against "close" and `-m 2` against "hold".
- **Expected vs actual:** Windows timeout ("hold"): System32 8.23.0 `[28 7 0]`, port `[28 7 10]`. Linux success ("close"): WSL 8.18 and byo-curl 8.23.0 `[0 14 10]`, port `[0 7 0]`. Linux timeout: byo-curl 8.23.0 `[28 14 10]`, port `[28 7 10]`. Windows success matches (`[0 7 0]`). (curl's 14 counts the 7 received bytes twice.)
- **Likely location:** `Original/Protocols/Telnet/Curl.Original.Protocol.Telnet.UnitLibrary/TelnetProtocolHandler.cs`, the counters reported when the transfer ends.
- **Acceptance check:** each case prints curl's values on that platform, or an ADR records reporting the true byte counts as a deliberate deviation.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] each case prints curl's values on that platform, or an ADR records reporting the true byte counts as a deliberate deviation.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Telnet/Curl.Original.Protocol.Telnet.UnitTests/FitnessStd432Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: the telnet handler left %{size_download} and %{size_upload} to the engine, which printed the bytes received once and the upload stream position (0 on success, the file size on failure). curl counts each received byte twice on Linux and macOS (upload bytes read) and reports upload 0 on Windows.
Fix: TelnetProtocolHandler.WithCurlsSizes stamps the report of an exit 0 or -m timed-out session per platform; TransferReport.UploadSizeIsFinal makes the engine keep a handler's zero. Test: FitnessStd432Tests (platform injected via RunsOnWindows, so both answers are pinned everywhere) plus an engine test for the flag.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: ee6979a9 ce913478 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. Telnet size_download/size_upload follow curl per platform
