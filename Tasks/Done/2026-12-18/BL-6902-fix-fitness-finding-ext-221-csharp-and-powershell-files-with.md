---
id: BL-6902
title: Fix fitness finding EXT-221: --csharp and --powershell files with credentials are created 644 on Linux
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/CodeGeneration/Curl.Extension.CodeGeneration.UnitLibrary/CodeFile.cs]
requirement: none
created: 2026-12-18
completed: 2026-12-18
---
# BL-6902 — Fix fitness finding EXT-221: --csharp and --powershell files with credentials are created 644 on Linux

## Goal

EXT-221 no longer reproduces: on Linux and macOS the generated --csharp and --powershell files are created with mode 0600; Windows is unchanged.

## Context

From the outside fitness review of 2026-12-18T1524, run against commit `ba57f4cce5` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Part B (EXT-) findings are judged against the port's own help text, documentation, ADRs and the protocol's specification, never against curl (root `CLAUDE.md`, "Extensions"). The review file is `Curl-Fitness-Review-2026-12-18T1524.md`; its Part B and "Release readiness verdict" hold the full text.

The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or a C# file-based app (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that the finding still reproduces on the current branch first.

Low severity as filed, a security blocker for release. Use UnixCreateMode 0600 as HarTransferHook does (EXT-206 fix, ADR-1595 decision 4). The mode test is [OSCondition]-pinned off Windows.

The finding(s), verbatim:

### EXT-221: `--csharp` and `--powershell` files that embed credentials are created world-readable (644) on Linux

- **Severity:** Low (credential exposure to other local users) · **Confidence:** Confirmed · **Area:** code generation · **Platform:** Linux
- **Server:** any HTTP server.
- **Repro:** with `umask 022`: `curl -sS --csharp gl.cs --powershell gl.ps1 -u u:CGSECRET http://127.0.0.1:P/echo -o /dev/null; stat -c "%a %n" gl.cs gl.ps1; grep Basic gl.cs`
- **Expected:** the protection the port now gives every other file that holds request secrets: `--har` 0600, `--record` 0700/0600, `--log-file` 0600, `--cache-dir` and the token cache 0600 (EXT-206 fix, ADR-1595 decision 4). ADR-1138 says the generated code carries `-u` as `Basic`, `--oauth2-bearer` as `Bearer` and every `-H`.
- **Actual:** `644 gl.cs`, `644 gl.ps1`; `gl.cs` holds `Authorization: Basic dTpDR1NFQ1JFVA==`.
- **Likely location:** `Extended/Features/CodeGeneration/Curl.Extension.CodeGeneration.UnitLibrary/CodeFile.cs`: create the file with `UnixCreateMode` 0600, as `HarTransferHook` does.
- **Acceptance check:** the `stat` prints `600` for both files. Windows is unchanged.

The `touches` above are the review's "Likely location" files (checked to exist); widen them as the lane rules allow when the real cause sits elsewhere, and add the new test file.
## Acceptance criteria

- [x] The acceptance check of EXT-221 holds on the platforms the finding names.
- [x] A focused unit test per finding in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it needs no `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

BCL survey (ADR-1639): use FileStreamOptions.UnixCreateMode from the BCL, as the existing 0600 files do.

Fixed: CodeGenerationTransferHook creates each file with UnixCreateMode 0600 off Windows (same pattern as HarTransferHook). Tests: 49 passed in CodeGeneration.UnitTests; Measure-CodeQuality 0 failing members.

## Log

- 2026-12-18: Created.
- 2026-12-18: Backlog -> Doing. Criteria at claim: 5157eedc 67289245 06ae493a c271975f efc6e1b7.
- 2026-12-18: Doing -> Done. EXT-221 fixed: code files created 0600 off Windows; unit tests and gates green
