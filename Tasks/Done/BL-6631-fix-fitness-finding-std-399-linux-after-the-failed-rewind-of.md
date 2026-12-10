---
id: BL-6631
title: Fix fitness finding STD-399: Linux: after the failed rewind of an --anyauth -T - pipe upload, %{num_redirects} is 0; curl reports 1
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.AttemptFailures.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd399Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6631 â€” Fix fitness finding STD-399: Linux: after the failed rewind of an --anyauth -T - pipe upload, %{num_redirects} is 0; curl reports 1

## Goal

STD-399 from the outside fitness review of 2026-12-10T1200 no longer reproduces: Linux: after the failed rewind of an --anyauth -T - pipe upload, %{num_redirects} is 0; curl reports 1. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `STD-399`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, winget curl 8.18.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed · **Area:** write-out · **Platforms:** Linux
- **Mock:** reads the whole request body; without `Authorization` answers `401` with `WWW-Authenticate: Basic realm="x"` (keep-alive); with it answers `200 ok len=<n>`.
- **Repro:** `cat 25.txt | curl -sS -u u:p --anyauth -T - http://127.0.0.1:P/read401 -w "[%{http_code} %{num_redirects} %{exitcode}]\n"`
- **Expected** (byo-curl 8.23.0): `[401 1 65]`. **Actual:** `[401 0 65]`. A successful auth retry already reports 1 on both.
- **Likely location:** the `RewindForResend` failure path in `HttpProtocolHandler` (Original/Protocols/Http): count the follow before the seek fails.
- **Acceptance check:** the repro prints `[401 1 65]`.

The review named no file that exists, so `touches` is empty; set it once the cause is found.

## Acceptance criteria

- [x] the repro prints `[401 1 65]`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it must not need `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: d5a502ea 7a2e9792 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. A failed rewind of an --anyauth -T - pipe upload still counts one follow, so num_redirects is 1 as curl (STD-399)
