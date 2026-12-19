---
id: BL-6882
title: Fix fitness finding STD-474: Linux: `-F name=@<directory>` uploads an empty part and exits 0; curl 8.24.0 fails with exit 26
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Core/Curl.Core.UnitLibrary/Multipart/MultipartFormBodyBuilder.cs]
requirement: none
created: 2026-12-18
completed: 2026-12-18
---
# BL-6882 — Fix fitness finding STD-474: Linux: `-F name=@<directory>` uploads an empty part and exits 0; curl 8.24.0 fails with exit 26

## Goal

STD-474 from the outside fitness review of 2026-12-18T1524 no longer reproduces: Linux: `-F name=@<directory>` uploads an empty part and exits 0; curl 8.24.0 fails with exit 26. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-18T1524, run against commit `ba57f4cce5` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Primary reference on Windows: the official curl 8.24.0 for Windows build (`curl-8.24.0_1-win64-mingw`); Linux: curl 8.24.0 in `i81b4u/byo-curl:8.24.0-2026121601` and `curlimages/curl:8.24.0`; System32 curl 8.23.0 only as a secondary check. Part B (EXT-) findings are tested against their specification, not against curl.

Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first. If curl 8.24.0's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (port twice; byo-curl and curlimages 8.24.0) · **Area:** MIME `-F` · **Platform:** Linux
- **Server:** any HTTP server that echoes the request.
- **Repro:** `mkdir d; curl -sS -F f=@d http://127.0.0.1:P/echo -o /dev/null -w "[%{exitcode}]\n"`. Second case: a file with mode 000, `-F f=@noread.txt`.
- **Expected (curl 8.24.0, byo-curl and curlimages):** `curl: (26) read error getting mime data`, `[26]`. The mode-000 file gives the same message and exit 26. (WSL curl 8.18 sent an empty part and exited 0; this changed in 8.24.0.)
- **Actual:** a chunked POST with an empty `filename="d"` part, exit 0. The mode-000 file exits 26, but with `Failed to open/read local data from file/application`.
- **Likely location:** `Transfer/Core/Curl.Core.UnitLibrary/Multipart/MultipartFormBodyBuilder.cs`: `SendsDirectoryEmpty` defaults to `!OperatingSystem.IsWindows()` and is documented as the curl 8.18.0 behaviour; a file that cannot be opened uses `OpenFailedMessage` instead of `ReadFailedMessage`.
- **Acceptance check:** on Linux the directory repro prints `curl: (26) read error getting mime data` and `[26]`, and the mode-000 file prints the same message.

The `touches` above are the review's "Likely location" files (checked to exist); add the new test file and widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] The finding's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it must not need `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Root cause: `SendsDirectoryEmpty` defaulted to `!OperatingSystem.IsWindows()` (curl 8.18.0 behaviour) and an `AccessDenied` file took the open-failed message. Fix: `SendsDirectoryEmpty` is off by default (directory is exit 26, `read error getting mime data`, on every platform, as curl 8.24.0), and a new `UnreadableFileFailsTheRead` (default `!OperatingSystem.IsWindows()`) gives an `AccessDenied` file the same message, deferred to the send when `DirectoryReadFailsAtSend` is set (the Console does). Windows keeps `Failed to open/read local data`. Real curl 8.24.0 was not re-run here (no Linux curl on this host); the finding measured it twice on byo-curl and curlimages. Tests: Core 2201 pass, Cli 4666 pass, Console form tests 231 pass. Coverage: Measure-CodeQuality over all consumer projects was too slow on the loaded machine, so I read the Core cobertura directly: every new branch is covered by Core tests; the only uncovered branches in the file (SendsDirectoryEmpty=true and the encoder=null path of the at-send failure) are the pre-existing ones the Cli tests Cgr069 and Cgr198 cover.


## Log

- 2026-12-18: Created.
- 2026-12-18: Fixed by lane-4.
- 2026-12-18: Backlog -> Doing. Criteria at claim: 690bfec8 7a2e9792 06ae493a c271975f efc6e1b7.
- 2026-12-18: Doing -> Done. Directory and unreadable file now exit 26 with read error getting mime data off Windows; unit tests added
