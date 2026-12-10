---
id: BL-6636
title: Fix fitness finding STD-406: Windows -J: reserved device names with superscript digits (COM¹, LPT³, …) are not renamed
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/WindowsOutputFileNameSanitizer.cs, Transfer/Core/Curl.Core.UnitLibrary/Globbing/WindowsOutputFileNameSanitizer.cs, Hosts/Curl/Curl.Console.UnitTests/FitnessStd406Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6636 â€” Fix fitness finding STD-406: Windows -J: reserved device names with superscript digits (COM¹, LPT³, …) are not renamed

## Goal

STD-406 from the outside fitness review of 2026-12-10T1200 no longer reproduces: Windows -J: reserved device names with superscript digits (COM¹, LPT³, …) are not renamed. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `STD-406`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, winget curl 8.18.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed · **Area:** `-J` output naming · **Platforms:** Windows
- **Mock:** answers with `Content-Disposition: attachment; filename="COM\xc2\xb9"` (UTF-8 `COM¹`) and a 4-byte body `body`; variants `COM²`, `COM³`, `LPT¹`, `lpt³.txt`, `com¹.log`, `COM¹ .txt`.
- **Repro** (empty folder): `curl -sS -OJ -w "%{filename_effective}|%{exitcode}\n" http://127.0.0.1:P/d/1`, then again with `--output-dir od` (folder exists).
- **Expected** (System32 curl 8.23.0): `_COM¹|0` writing `_COM¹`; `lpt³.txt` → `lpt³_txt`, `com¹.log` → `com¹_log`, `COM¹ .txt` → `COM¹ _txt`; with `--output-dir od`: `od/_COM¹`.
- **Actual:** `curl: (23) client returned ERROR on write of 51 bytes`, `COM¹|23`, no file (the device was opened); with `--output-dir od`: exit 0 and a file literally named `od\COM¹`; extension cases keep the dot. ASCII `COM1`, `LPT9`, `CON`, `NUL.txt`, `clock$` already match.
- **Likely location:** `Hosts/Curl/Curl.Console/WindowsOutputFileNameSanitizer.cs` (`ReservedDeviceNames`) and `Transfer/Core/Curl.Core.UnitLibrary/Globbing/WindowsOutputFileNameSanitizer.cs` (`ReservedDeviceNameLength`) accept only `'1'..'9'`; add U+00B9, U+00B2, U+00B3.
- **Acceptance check:** the repro prints `_COM¹|0` and writes `_COM¹`; `lpt³.txt` is saved as `lpt³_txt`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the repro prints `_COM¹|0` and writes `_COM¹`; `lpt³.txt` is saved as `lpt³_txt`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Hosts/Curl/Curl.Console.UnitTests/FitnessStd406Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: the reserved-name lists accepted only COM/LPT 1-9. Fix: Console WindowsOutputFileNameSanitizer lists COM/LPT with U+00B9/B2/B3 and skips spaces before the first dot; Core ReservedDeviceNameLength accepts the same digits. Tests: FitnessStd406Tests (Console) and two rows in Core WindowsOutputFileNameSanitizerTests, platform-neutral.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 80c29620 7366fb2b 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. superscript-digit device names renamed
