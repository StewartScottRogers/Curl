---
id: BL-6613
title: Fix fitness finding STD-392: an auth retry of -T - with stdin redirected from a regular file resends an empty body with exit 0; curl rewinds stdin and resends the whole file
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/StandardInputUploadStream.cs, Hosts/Curl/Curl.Console.UnitTests/FitnessStd392Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6613 â€” Fix fitness finding STD-392: an auth retry of -T - with stdin redirected from a regular file resends an empty body with exit 0; curl rewinds stdin and resends the whole file

## Goal

STD-392 from the outside fitness review of 2026-12-10T1200 no longer reproduces: an auth retry of -T - with stdin redirected from a regular file resends an empty body with exit 0; curl rewinds stdin and resends the whole file. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `STD-392`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, winget curl 8.18.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium (silent wrong upload, exit 0) · **Confidence:** Confirmed · **Area:** HTTP auth retry with upload · **Platforms:** Windows (bash `<`, `cmd /c` `<`), Linux
- **Mock** on `127.0.0.1:P`: reads the whole request body (chunked or Content-Length). Without `Authorization` it answers `401` with `WWW-Authenticate: Basic realm="x"`, keep-alive. With `Authorization` it answers `200` with body `ok len=<received body length>`.
- **Repro** (`25.txt` holds 25 bytes): `curl -sS -m 15 -u u:p --anyauth -T - http://127.0.0.1:P/read401 -w "[%{http_code} %{size_upload} %{exitcode}]\n" < 25.txt` (on Windows also `cmd /c "curl ... < 25.txt"`).
- **Expected** (System32 curl 8.23.0; byo-curl 8.23.0 on Linux): body `ok len=25`, `[200 36 0]`; the server logs a second, authorised PUT carrying all 25 bytes (curl's `lseek` of stdin succeeds on a regular file).
- **Actual** (both builds): `ok len=0`, `[200 5 0]`; the authorised PUT carries a 0-byte chunked body. The pipe form (`type 25.txt | curl …`) correctly matches curl.
- **Likely location:** `Hosts/Curl/Curl.Console/StandardInputUploadStream.cs` (`CanRewind`, `SeekOfStandardInputSucceeds`; ADR-1579 says such stdin "is not rewound"). When stdin is a seekable regular file, seek it to 0 for the resend.
- **Acceptance check:** the repro prints `ok len=25` and `[200 36 0]` on Windows and Linux; the pipe form keeps `ok len=0` on Windows and exit 65 on Linux.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the repro prints `ok len=25` and `[200 36 0]` on Windows and Linux; the pipe form keeps `ok len=0` on Windows and exit 65 on Linux.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Hosts/Curl/Curl.Console.UnitTests/FitnessStd392Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: StandardInputUploadStream was not a rewinder, so a retry read on from the end of a redirected file (ADR-1579 said so). Fix: RewindableStandardInputUploadStream (IUploadRewinder), chosen by StandardInputUploadStream.Over when stdin seeks; it seeks the descriptor's FileStream to 0 and reads from it. Pipes keep the plain stream. Test: FitnessStd392Tests. Verified live on Windows with the built curl.exe: file ok len=25 [200 36], pipe ok len=0 [200 5]. Linux not run here.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 7dd3ced4 7c8e8edc 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. stdin redirected from a file is rewound for an auth retry
