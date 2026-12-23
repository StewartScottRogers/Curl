---
id: BL-7153
title: Fix fitness finding STD-605: `-L -O -J` overwrites an existing local file named by the redirect
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/RemoteHeaderNameStream.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/FileWriteMode.cs, Hosts/Curl/Curl.Console/DeferredOutputFileStream.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7153 — Fix fitness finding STD-605: `-L -O -J` overwrites an existing local file named by the redirect

## Goal

Finding STD-605 from the outside fitness review of 2026-12-23T0615 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL; `DarkFactory/SessionLanes/Get-ReferenceCurl.ps1` fetches it) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-605 [High] (new): `-L -O -J` overwrites an existing local file named by the redirect

- **Notation:** `P` is the port of any HTTP server and `U` is `http://127.0.0.1:P`. "Expected" is curl 8.24.0 run with the same arguments.
- **Severity:** High (data loss with exit 0; the server chooses the file name). **Confidence:** Confirmed, repeated on each platform. **Area:** `-J`, `-L`. **Platforms:** Windows, Linux.
- **Set-up:** `/r` answers `302` with `Location: /d/n.txt`. `/d/n.txt` answers 200 with body `new`.
- **Repro:** `echo MINE > n.txt; curl -sS -LOJ U/r; cat n.txt`
- **Expected (curl 8.24.0, and 8.23.0 on Windows):** `curl: (23) client returned ERROR on write of 4 bytes`, exit 23, and `n.txt` still holds `MINE`.
- **Actual:** exit 0, no message, `n.txt` holds `new`.
- **Also affected:** `--output-dir`, `-i`, `-R`, `-Z`, `--retry` and `--create-dirs`. Two URLs that redirect to the same name overwrite each other.
- **Control:** names from `Content-Disposition` are protected correctly.
- **Likely source:** `Hosts/Curl/Curl.Console/RemoteHeaderNameStream.cs`, `RenamesAfterLocation`. It calls `output.RenameBeforeOpen(path)`, and the file then seems to be opened with truncation. The `Content-Disposition` path uses `FileWriteMode.CreateNew` (`DeferredOutputFileStream.cs`).
- **Acceptance:** the repro exits 23 and `n.txt` holds `MINE`. With `--clobber` the file is replaced.
- **Second check by the orchestrator:** reproduced twice on Windows and twice on Linux; official curl 8.24.0 on Windows exits 23 and keeps the file.

## Acceptance criteria

- [x] STD-605's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Fixed by session lane 5 on 2026-12-23, commit `fix(cli): BL-7153 keep a local file that a redirect's Location names under -O -J`.

- Cause: only a `Content-Disposition` name was opened exclusively. A name taken from `Location` was opened to be replaced.
- Measured against curl 8.24.0 (official Windows build; `curlimages/curl:8.24.0` on Linux): a file already there under the redirect's name is kept, with exit 23. `--clobber` replaces it and `--no-clobber` writes `n-1.txt`. A `Location` that names nothing (`/`, `/d/`, `?q`, empty, or ending in `.` or `..`) keeps the name the URL gave, which curl 8.23.0 did not do, so the STD-307 tests changed. A backslash separates like a slash. A `Location` that names a file once the output is open (`-C`, or a `--retry` after an attempt that created it) ends with exit 23. Under `-i` the head waits for the body, so a transfer that fails before its body leaves no file.
- The built Curl gives the same files, exit codes, messages and `-w` values as curl 8.24.0 in every measured case on Windows, but one `-v` difference (BL-7229). A smaller set was run on Linux with the same build on the .NET runtime, also the same. macOS was not run.
- The defect was reproduced with the program built before the fix; the unit tests themselves were not run without it.
- Gates: `Curl.Console` 0 failing members.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 47780b38 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51407746445 passed
