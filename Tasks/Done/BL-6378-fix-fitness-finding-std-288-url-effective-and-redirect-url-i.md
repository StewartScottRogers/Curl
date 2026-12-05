---
id: BL-6378
title: Fix fitness finding STD-288: `%{url_effective}` and `%{redirect_url}` include URL credentials; curl strips them
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/EasyHandleWriteOutInfo.cs, CommandLine/Output/Curl.Output.UnitLibrary/TransferWriteOutVariables.cs, Hosts/Curl/Curl.Console.UnitTests/WriteOutUrlCredentialsTests.cs]
requirement: none
created: 2026-12-04
completed: 2026-12-04
---
# BL-6378 — Fix fitness finding STD-288: `%{url_effective}` and `%{redirect_url}` include URL credentials; curl strips them

## Goal

STD-288 from the outside fitness review of 2026-12-04T2128 no longer reproduces: `%{url_effective}` and `%{redirect_url}` include URL credentials; curl strips them. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-04T2128 (`Documentation/Reviews/Curl-Fitness-Review-2026-12-04T2128.md`, finding `STD-288`), run against commit `10825506c7` (the ADR-1540 folder-move merge) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528).

In the finding, .NET is this Curl; REF1 is Windows' own `C:\Windows\System32\curl.exe` 8.23.0 unless the finding names another reference (REF2 Git for Windows `curl.exe` 8.22.0, REF3 WSL Ubuntu curl 8.18.0). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Source paths in the finding use the nested layout of ADR-1540. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium (credentials printed into logs and scripts) · **Confidence:** Confirmed (Windows 2 runs, Linux 1) · **Area:** write-out
- **Repro:** (1) `curl -sS -o NUL -w "[%{url_effective}|%{url}]" http://u:p@127.0.0.1:P/get`; (2) a mock answering `302` with `Location: http://user:secret@127.0.0.1:P/get`: `curl -sS -o NUL -w "[%{redirect_url}]" <mock>`, then `curl -sS -L -o NUL -w "[%{url_effective}]" <mock>`; also `%{json}`.
- **Expected (REF1 8.23.0; byo-curl 8.23.0 and WSL 8.18 the same):** (1) `[http://127.0.0.1:P/get|http://u:p@127.0.0.1:P/get]`; (2) `[http://127.0.0.1:P/get]` for both; `"url_effective"` in `%{json}` has no credentials.
- **Actual (.NET, Windows and Linux):** `http://u:p@127.0.0.1:P/get` and `http://user:secret@127.0.0.1:P/get` in every case.
- **Likely location:** `Hosts/Curl/Curl.Console/EasyHandleWriteOutInfo.cs` (`RedirectUrl`, effective URL) and `CommandLine/Output/Curl.Output.UnitLibrary/TransferWriteOutVariables.cs`: drop the userinfo from `url_effective` and `redirect_url`; keep it in `%{url}`.
- **Acceptance check:** both repros print the REF1 strings above.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] both repros print the REF1 strings above.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Hosts/Curl/Curl.Console.UnitTests/WriteOutUrlCredentialsTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-04: Created.
- 2026-12-04: Backlog -> Doing. Criteria at claim: 01fdae01 f9719ee6 06ae493a efc6e1b7.
- 2026-12-04: Doing -> Done. url_effective, redirect_url and urle parts print no URL credentials, as curl 8.23.0
