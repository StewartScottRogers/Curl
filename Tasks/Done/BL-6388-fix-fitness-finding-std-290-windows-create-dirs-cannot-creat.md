---
id: BL-6388
title: Fix fitness finding STD-290: Windows: `--create-dirs` cannot create directories when the full path is longer than 260 characters
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/DeferredOutputFileStream.cs, Hosts/Curl/Curl.Console.UnitTests/CreateDirsLongPathTests.cs]
requirement: none
created: 2026-12-04
completed: 2026-12-05
---
# BL-6388 — Fix fitness finding STD-290: Windows: `--create-dirs` cannot create directories when the full path is longer than 260 characters

## Goal

STD-290 from the outside fitness review of 2026-12-04T2128 no longer reproduces: Windows: `--create-dirs` cannot create directories when the full path is longer than 260 characters. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-04T2128 (`Documentation/Reviews/Curl-Fitness-Review-2026-12-04T2128.md`, finding `STD-290`), run against commit `10825506c7` (the ADR-1540 folder-move merge) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528).

In the finding, .NET is this Curl; REF1 is Windows' own `C:\Windows\System32\curl.exe` 8.23.0 unless the finding names another reference (REF2 Git for Windows `curl.exe` 8.22.0, REF3 WSL Ubuntu curl 8.18.0). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Source paths in the finding use the nested layout of ADR-1540. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (2 runs) · **Area:** output files; a curl 8.23.0 change ("add Unicode and long-filename support to --create-dir")
- **Repro:** from a directory about 90 characters deep: `curl -sS --create-dirs -o "<100×a>/<107×b>/<68×c>/f.txt" http://127.0.0.1:P/anything/x` (full path ~368 characters).
- **Expected (REF1 8.23.0):** creates the tree and the file, exit 0.
- **Actual (.NET Windows):** `curl: Error creating directory aaaa…/bbbb…` then `curl: (23) Failed writing received data to disk/application`. With the directories already present the port writes the file. Git curl 8.22.0 also fails (an 8.23.0 change missed).
- **Likely location:** the `--create-dirs` directory creation in `Hosts/Curl/Curl.Console` (`DeferredOutputFileStream.cs` or the physical file-system helper): create with `\\?\`-prefixed or long-path-aware calls.
- **Acceptance check:** the repro exits 0 and the file exists.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the repro exits 0 and the file exists.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Hosts/Curl/Curl.Console.UnitTests/CreateDirsLongPathTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-04: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: b86b5922 1d0dc13a 06ae493a efc6e1b7.
- 2026-12-05: Production PhysicalOutputPaths no longer passes the 248-character limit on Windows (ADR-1543 supersedes ADR-0964); Cgr188 production test replaced by CreateDirsLongPathTests (368-char tree, temp dir). Repro `curl -sS --create-dirs -o <100a>/<107b>/<68c>/f.txt` against a PowerShell loopback server: Curl.Console exit 0, 337-char file exists. Windows curl.exe 8.23.0 on this machine fails it (LongPathsEnabled=0, so only an OS setting lets it succeed); Curl succeeds either way. Curl.Console quality: 0 failing members.
- 2026-12-05: Doing -> Done. --create-dirs makes directories past MAX_PATH on Windows
