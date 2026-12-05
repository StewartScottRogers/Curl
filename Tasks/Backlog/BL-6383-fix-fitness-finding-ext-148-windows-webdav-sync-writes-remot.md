---
id: BL-6383
title: Fix fitness finding EXT-148: Windows: `--webdav-sync` writes remote names ending in a dot or a space onto a different local file, and creates device-name files such as `CON`
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/WebDavTools/Curl.Extension.WebDavTools.UnitLibrary/Sync/WebDavSyncPlanner.cs, Extended/Features/WebDavTools/Curl.Extension.WebDavTools.UnitTests/WebDavSyncWindowsNameRefusalTests.cs]
requirement: none
created: 2026-12-04
completed:
---
# BL-6383 — Fix fitness finding EXT-148: Windows: `--webdav-sync` writes remote names ending in a dot or a space onto a different local file, and creates device-name files such as `CON`

## Goal

EXT-148 from the outside fitness review of 2026-12-04T2128 no longer reproduces: Windows: `--webdav-sync` writes remote names ending in a dot or a space onto a different local file, and creates device-name files such as `CON`. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-04T2128 (`Documentation/Reviews/Curl-Fitness-Review-2026-12-04T2128.md`, finding `EXT-148`), run against commit `10825506c7` (the ADR-1540 folder-move merge) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528).

In the finding, .NET is this Curl; REF1 is Windows' own `C:\Windows\System32\curl.exe` 8.23.0 unless the finding names another reference (REF2 Git for Windows `curl.exe` 8.22.0, REF3 WSL Ubuntu curl 8.18.0). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Source paths in the finding use the nested layout of ADR-1540. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium (silent wrong file content) · **Confidence:** Confirmed (2 runs) · **Area:** extension option `--webdav-sync`, Windows build
- **Mock:** a Python WebDAV server on `127.0.0.1:39852`: `PROPFIND /c/` returns a 207 listing `/c/x.txt`, `/c/x.txt.` and `/c/y.txt%20` (each with `getcontentlength` and `getlastmodified`); `GET` returns the request path as the body. A second listing names `/d/CON` and `/d/aux.txt`.
- **Repro:** `curl -sS --webdav-sync c http://127.0.0.1:39852/c/`, then `cat c/x.txt`, then run the sync again; also sync `/d/`.
- **Expected (the port's own rule in `WebDavSyncPlanner`):** names Windows cannot hold are refused "on every platform" so nothing lands in the wrong place: names ending in `.` or space and reserved device names are reported `refused`.
- **Actual (.NET Windows):** first sync prints `downloaded c\x.txt`, `downloaded c\x.txt.`, `downloaded c\y.txt `, exit 0; `c/x.txt` then holds `/c/x.txt.` (the server's `x.txt` overwritten by `x.txt.`) and `y.txt ` became `y.txt`; the second run prints `current c\x.txt.` and `downloaded c\x.txt`, so the two keep overwriting each other. A real file named `CON` is created (PowerShell `Remove-Item` and `rd` cannot delete it; Git Bash `rm -rf` can).
- **Likely location:** `Extended/Features/WebDavTools/Curl.Extension.WebDavTools.UnitLibrary/Sync/WebDavSyncPlanner.cs` (`WebDavSyncRefusalKind` checks).
- **Acceptance check:** the repro prints `refused` for `/c/x.txt.`, `/c/y.txt%20`, `/d/CON` and `/d/aux.txt`, and `c/x.txt` contains `/c/x.txt`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [ ] the repro prints `refused` for `/c/x.txt.`, `/c/y.txt%20`, `/d/CON` and `/d/aux.txt`, and `c/x.txt` contains `/c/x.txt`.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Features/WebDavTools/Curl.Extension.WebDavTools.UnitTests/WebDavSyncWindowsNameRefusalTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `curl --ai-help` stays right for the option whose behaviour changes (BL-911).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-04: Created.
