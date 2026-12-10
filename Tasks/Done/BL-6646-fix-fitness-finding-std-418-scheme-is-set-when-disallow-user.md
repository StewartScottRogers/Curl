---
id: BL-6646
title: Fix fitness finding STD-418: %{scheme} is set when --disallow-username-in-url rejects the URL; curl leaves it empty
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/CurlCommandRunner.WriteOut.cs, Hosts/Curl/Curl.Console.UnitTests/FitnessStd418Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6646 â€” Fix fitness finding STD-418: %{scheme} is set when --disallow-username-in-url rejects the URL; curl leaves it empty

## Goal

STD-418 from the outside fitness review of 2026-12-10T1200 no longer reproduces: %{scheme} is set when --disallow-username-in-url rejects the URL; curl leaves it empty. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `STD-418`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, winget curl 8.18.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed · **Area:** write-out · **Platforms:** Windows
- **Repro:** `curl -sS --disallow-username-in-url pop3://u:p@127.0.0.1:1/ -w "[%{exitcode} s=%{scheme}]\n"` (also `imap://`, `http://`)
- **Expected** (System32 curl 8.23.0): `[67 s=]`. **Actual:** `[67 s=pop3]` (and `imap`, `http`).
- **Likely location:** `Hosts/Curl/Curl.Console/CurlCommandRunner.WriteOut.cs`, `ReportWriteOutInfo`: `HasNoConnectionSchemeOrReferer` is not set for this early rejection.
- **Acceptance check:** the repro prints `[67 s=]` for each scheme.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the repro prints `[67 s=]` for each scheme.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Hosts/Curl/Curl.Console.UnitTests/FitnessStd418Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: the early exit-67 rejection (no report) fell through to the URL's scheme in TransferInfoFromReport.RequestSchemeOf. Fix: that rejection (exit 67, no report, credentials-in-URL message) yields no scheme. Measured System32 curl 8.23.0: pop3/imap/http print [67 s=]; unsupported scheme (exit 1) and bad port (exit 3) also print empty, which Curl already did. Tests: FitnessStd418Tests (runner) and Curl.Engine Std418Tests.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 14277c2b e640f0d0 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. scheme empty for the early --disallow-username-in-url rejection
