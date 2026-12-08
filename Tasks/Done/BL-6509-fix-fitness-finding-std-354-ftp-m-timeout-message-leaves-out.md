---
id: BL-6509
title: Fix fitness finding STD-354: FTP `-m` timeout message leaves out 'out of N bytes' when the size is known and no data has arrived
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Core/Curl.Core.UnitLibrary/MaxTimeWatchdog.cs, Transfer/Core/Curl.Core.UnitTests/FitnessStd354Tests.cs]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6509 — Fix fitness finding STD-354: FTP `-m` timeout message leaves out 'out of N bytes' when the size is known and no data has arrived

## Goal

STD-354 from the outside fitness review of 2026-12-07T0124 no longer reproduces: FTP `-m` timeout message leaves out "out of N bytes" when the size is known and no data has arrived. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `STD-354`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (4+ runs, Windows) · **Area:** FTP download, `-m`
- **Setup:** a scripted FTP server answers `SIZE hello.txt` with `213 16`, and RETR with `150 Opening`, then sends no data and holds the data connection open.
- **Repro:** `curl-port -sS -m 4 -u a:b ftp://127.0.0.1:<p>/hello.txt`; also with `-C 4`.
- **Expected (System32 curl 8.23.0):** `curl: (28) Operation timed out after 40xx milliseconds with 0 out of 16 bytes received`, exit 28; with `-C 4`, `0 out of 12 bytes`.
- **Actual:** `curl: (28) Operation timed out after 40xx milliseconds with 0 bytes received`, exit 28.
- **Likely location:** `Transfer/Core/Curl.Core.UnitLibrary/MaxTimeWatchdog.cs`, `OperationTimedOutMessage` (around lines 189–196): `expectedTotal` stays null until the first data arrives; use the SIZE result (minus any resume offset) as soon as it is known.
- **Acceptance check:** the repro prints `… with 0 out of 16 bytes received`, and with `-C 4` `0 out of 12 bytes`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the repro prints `… with 0 out of 16 bytes received`, and with `-C 4` `0 out of 12 bytes`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Core/Curl.Core.UnitTests/FitnessStd354Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: MaxTimeWatchdog's progress wrapper ignored ReportDownloadSizeKnown (FTP sends it after SIZE, before RETR), so expectedTotal stayed null until the first ReportDownloaded and the timeout message said "with 0 bytes received".

Fix: the wrapper now records the announced size as expectedTotal (then forwards). FTP already announces the size minus the resume offset.

Measured (loopback PowerShell FTP stand-in: SIZE 213 16, RETR 150 then no data, data connection held open): System32 curl 8.23.0 printed "Operation timed out after 4016 milliseconds with 0 out of 16 bytes received" (exit 28), and with -C 4 "0 out of 12 bytes received". Curl (Debug build) printed the same text, 0 out of 16 and 0 out of 12, exit 28.

Verified: dotnet build Curl.slnx -warnaserror clean; Curl.Core.UnitTests fast tests 2126 passed, 0 failed; Measure-CodeQuality.ps1 -Library Curl.Core.UnitLibrary reports 0 failing members. New test FitnessStd354Tests is platform-neutral (fake clock). Not run: the other test projects (only MaxTimeWatchdog changed), CI on Linux and macOS.
## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 9c27184a 42b44b6c 06ae493a efc6e1b7.
- 2026-12-07: Doing -> Done. Watchdog records FTP SIZE as the expected total; matches curl 8.23.0
