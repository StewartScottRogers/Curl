---
id: BL-6659
title: Re-fix fitness finding STD-387: %{method} is GET when an upload, POST or HEAD fails to connect; curl reports PUT, POST or HEAD
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/CurlCommandRunner.WriteOut.cs, Hosts/Curl/Curl.Console.UnitTests/FitnessStd387Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6659 â€” Re-fix fitness finding STD-387: %{method} is GET when an upload, POST or HEAD fails to connect; curl reports PUT, POST or HEAD

## Goal

STD-387 from the outside fitness review of 2026-12-10T1200 still reproduces in part (NOT FIXED): an earlier task fixed the rest, and only what the finding's Status or Fixed part line leaves open is to be fixed: %{method} is GET when an upload, POST or HEAD fails to connect; curl reports PUT, POST or HEAD. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `STD-387`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, winget curl 8.18.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

Already partly worked by an earlier task: search `Tasks/Done` for `STD-387` and read its Notes before starting; do not redo what it fixed.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed · **Area:** write-out · **Platforms:** Windows, Linux
- **Repro:** `curl -s -T f http://127.0.0.1:1/x -w "%{method}/%{exitcode}\n"`; also `-d x`, `-F a=b`, `-I`, `-T` on `ftp://`, `smtp://`, `imap://`, `tftp://`, and a DNS failure (`http://nonexistent.invalid/`).
- **Expected** (System32 curl 8.23.0, byo-curl 8.23.0): `PUT/7`, `POST/7`, `POST/7`, `HEAD/7`, the upload method for each scheme, and `PUT/6` for a DNS failure with `-T`.
- **Actual:** `GET/7` (and `GET/6`) in every case. Commit 5081d8868 changed only the path where a transfer never starts, which is now wrong the other way (STD-391).
- **Likely location:** the failure report from the transfer engine carries `Method="GET"`, so `result.Report?.Method ?? RequestMethodOf(...)` in `Hosts/Curl/Curl.Console/CurlCommandRunner.WriteOut.cs:220` never falls back.
- **Acceptance check:** `curl -s -T f http://127.0.0.1:1/x -w "%{method}/%{exitcode}\n"` prints `PUT/7`; `-d x` prints `POST/7`; `-I` prints `HEAD/7`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] `curl -s -T f http://127.0.0.1:1/x -w "%{method}/%{exitcode}\n"` prints `PUT/7`; `-d x` prints `POST/7`; `-I` prints `HEAD/7`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Hosts/Curl/Curl.Console.UnitTests/FitnessStd387Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes
Cause: the console prints -w from the easy handle's answers when the transfer's report is the handle's own, and a connect or resolve failure's report (FailedConnectReport) names no Method, so the engine's TransferInfoFromReport gave GET and BL-6624's FailedRequestMethodOf fallback never ran. Fix: CurlCommandRunner.WriteOutVariables lays EasyEffectiveMethodOf over the handle's info: a failed transfer whose report has no Method takes FailedRequestMethodOf (same rule as BL-6624). Verified with the built curl.exe against 127.0.0.1:1: -T PUT/7, -d POST/7, -F POST/7, -I HEAD/7; -T to a nonexistent host PUT/6. Test: FitnessStd387Tests.RunAsync_ConnectFailureWhoseReportNamesNoMethod_PrintsTheMethodTheOptionsGive (5 cases); FitnessStd391Tests still green; Curl.Console.UnitTests 3731 passed.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 343596c8 888b834e 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. Easy-handle write-out info now takes the options' method when a failed report names none
