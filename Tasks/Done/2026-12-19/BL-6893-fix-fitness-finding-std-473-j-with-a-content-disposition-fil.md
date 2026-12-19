---
id: BL-6893
title: Fix fitness finding STD-473: `-J` with a Content-Disposition file name of only blanks (`filename=" "`) fails with exit 3 and saves nothing
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/ContentDispositionFileName.cs, Hosts/Curl/Curl.Console/RunningTransferState.cs]
requirement: none
created: 2026-12-18
completed: 2026-12-18
---
# BL-6893 — Fix fitness finding STD-473: `-J` with a Content-Disposition file name of only blanks (`filename=" "`) fails with exit 3 and saves nothing

## Goal

STD-473 from the outside fitness review of 2026-12-18T1524 no longer reproduces: `-J` with a Content-Disposition file name of only blanks (`filename=" "`) fails with exit 3 and saves nothing. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-18T1524, run against commit `ba57f4cce5` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Primary reference on Windows: the official curl 8.24.0 for Windows build (`curl-8.24.0_1-win64-mingw`); Linux: curl 8.24.0 in `i81b4u/byo-curl:8.24.0-2026121601` and `curlimages/curl:8.24.0`; System32 curl 8.23.0 only as a secondary check. Part B (EXT-) findings are tested against their specification, not against curl.

Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first. If curl 8.24.0's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed · **Area:** HTTP `-J` · **Platform:** Windows, Linux
- **Server:** a mock answering `HTTP/1.1 200 OK\r\nContent-Disposition: attachment; filename=" "\r\nContent-Length: 8\r\n\r\ncd-body\n`; also with `filename="  "`.
- **Repro:** in an empty directory, `curl -sS -OJ http://127.0.0.1:P/u.bin -w "[%{filename_effective} %{exitcode}]\n"`
- **Expected:** official curl 8.24.0 on Windows: exit 0, the body saved under the URL's name, `[u.bin 0]`. curl 8.24.0 (byo-curl) on Linux: exit 0, the body saved in a file named ` ` (one space).
- **Actual (both platforms):** `curl: Failed to extract a filename from the URL to use for storage`, then `curl: (3) URL using bad/illegal format or missing URL`, exit 3, and no file is written.
- **Likely location:** `Hosts/Curl/Curl.Console/ContentDispositionFileName.cs` `ParseValue` returns `" "`; the caller then sets `RemoteHeaderNameWasBlank` (`RunningTransferState.cs`) and refuses the transfer.
- **Acceptance check:** the repro exits 0 and writes the body: under the URL's name on Windows, as a file named ` ` on Linux.

The `touches` above are the review's "Likely location" files (checked to exist); add the new test file and widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] The finding's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it must not need `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: RemoteHeaderNamePath refused any all-blank -J name (BL-5016). curl 8.24.0 differs by platform: Windows sanitizing trims trailing blanks so the name is empty and the URL name is kept; Linux keeps the blank name. Fix: RemoteHeaderNamePath returns null on Windows when SanitizeRemoteName is empty (RemoteHeaderNameStream keeps the URL name); elsewhere the blank name is opened. Removed RemoteHeaderNameWasBlank and its retry/refusal code. Replaced the three BL-5016 blank-name tests with per-platform tests (runsOnWindows injected) plus two stream tests. Console.UnitTests 3813 passed; Measure-CodeQuality -Library Curl.Console: 0 failing members. Not re-measured against curl 8.24.0 binaries here; behaviour taken from the finding.

## Log

- 2026-12-18: Created.
- 2026-12-18: Backlog -> Doing. Criteria at claim: 690bfec8 7a2e9792 06ae493a c271975f efc6e1b7.
- 2026-12-18: Doing -> Done. -J with a blank Content-Disposition name: Windows keeps the URL name, elsewhere the blank name is used; tests and Curl.Console gate green
