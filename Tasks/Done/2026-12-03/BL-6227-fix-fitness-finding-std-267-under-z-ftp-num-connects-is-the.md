---
id: BL-6227
title: Fix fitness finding STD-267: under -Z, FTP %{num_connects} is the connection count of the whole parallel batch instead of each transfer's own
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Original.Protocol.Ftp.UnitLibrary/FtpSession.cs, Curl.Engine.UnitLibrary/ConnectionEndPointRecorder.cs, Curl.Original.Protocol.Ftp.UnitTests/FtpParallelNumConnectsTests.cs]
requirement: none
created: 2026-12-02
completed: 2026-12-03
---
# BL-6227 — Fix fitness finding STD-267: under -Z, FTP %{num_connects} is the connection count of the whole parallel batch instead of each transfer's own

## Goal

STD-267 from the outside fitness review of 2026-12-02T1448 no longer reproduces: under -Z, FTP %{num_connects} is the connection count of the whole parallel batch instead of each transfer's own. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-02T1448, run against commit `12af970d99` (the `preview` release binaries, Windows x64 and Linux x64).

In the finding, .NET is this Curl (the `preview` release build), REF1 is Git for Windows `curl.exe` 8.22.0 (Schannel, WinLDAP), REF2 is WSL Ubuntu curl 8.18.0 (OpenSSL, nghttp2, OpenLDAP, libssh2, MIT krb5).

Curl is now retargeting to curl 8.23.0 (ADR-1528): where the finding quotes curl 8.22.0 or 8.18.0 output, re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and real servers in Docker (pinned images named below); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows, 3 runs) · **Area:** FTP write-out with `-Z`, Windows build (Linux not run).
- **Server:** the vsftpd container from STD-266 with `hello.txt`, `dir/a.txt` and `dir/sub/in.txt`.
- **Repro:** `curl -sS -u test:test -w "[%{num_connects}]" -Z -o /dev/null -o /dev/null -o /dev/null ftp://127.0.0.1:45021/hello.txt ftp://127.0.0.1:45021/dir/a.txt ftp://127.0.0.1:45021/dir/sub/in.txt`
- **Expected (REF1 8.22):** `[2][2][2]` (one control and one data connection per transfer).
- **Actual (.NET Windows):** `[6][6][6]` in one run, `[4][4][4]` in another. HTTP `-Z` prints `[1][1][1]`; FTP `-Z --parallel-max 1` matches REF.
- **Likely location:** the FTP connection counter in parallel mode is shared across transfers: `Curl.Original.Protocol.Ftp.UnitLibrary/FtpSession.cs` / `Curl.Engine.UnitLibrary/ConnectionEndPointRecorder`.
- **Acceptance check:** the repro prints `[2][2][2]`.

The `touches` above are the review's "Likely location" files (checked to exist) plus the new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the repro prints `[2][2][2]`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Original.Protocol.Ftp.UnitTests/FtpParallelNumConnectsTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Cause: under -Z all transfers of an option group share one dispatcher and so one `ConnectionEndPointRecorder`; its `connectionsOpened` count was one field, cleared by whichever transfer started last, so each FTP transfer reported the batch's control and data connections (4 to 6). HTTP counts its own connections on its report, which is why `-Z` HTTP was right.
- Fix: `ConnectionEndPointRecorder.EndPoints.cs` keeps the opened and failed-after-opening counts in a `ConnectionCounts` object held in an `AsyncLocal`; `Clear` gives each transfer its own, so connects recorded in a transfer's flow count for it alone. Other recorder state (first end points, timings) is unchanged and still shared; not in scope.
- Reference measured: curl 8.23.0 (PortableGit ucrt64, Schannel) against a loopback FTP mock (C# file-based app, PASV/EPSV/RETR), `-Z` with three URLs, `-w "[%{num_connects}]"` prints `[2][2][2]`. Before the fix Curl printed `[5][5][5]`, `[6][6][6]`, `[4][4][5]`; after, `[2][2][2]` on three runs.
- Test: `Curl.Engine.UnitTests/EndPointReportingProtocolHandlerParallelConnectionCountTests.cs` (three interleaved FTP transfers over one recorder each count 2; fails without the fix; two sequential transfers each count 1). It sits in Curl.Engine.UnitTests, the fixed library's own test project, not the Ftp one the task named, because the fix is in Curl.Engine.UnitLibrary and Ftp.UnitTests does not reference it. Platform-neutral, no Integration category.
- Ran (fast): Curl.Engine.UnitTests 3410 passed, Curl.Console.UnitTests 3629, Curl.Conformance.UnitTests 4473, Curl.Api.UnitTests 1040, Libcurl.UnitTests 1583, Curl.Output.UnitTests 920, all 0 failed; whole-solution `dotnet build` 0 warnings, 0 errors.
- Quality: Measure-CodeQuality.ps1 -Library Curl.Engine.UnitLibrary -SkipTestRun -ResultsDirectory over Curl.Engine.UnitTests' coverage only (not every test project reaching the library): the report's 60 failing members are other files only Console/other tests cover; none is in ConnectionEndPointRecorder, whose members are all fully covered with complexity within limits.

## Log

- 2026-12-02: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: 67317cce e564357e 06ae493a efc6e1b7.
- 2026-12-03: Doing -> Done. STD-267 fixed: -Z FTP num_connects counted per transfer (AsyncLocal counts in ConnectionEndPointRecorder); prints [2][2][2] as curl 8.23.0
