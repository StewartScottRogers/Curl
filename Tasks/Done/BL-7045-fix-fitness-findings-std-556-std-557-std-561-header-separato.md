---
id: BL-7045
title: Fix fitness findings STD-556, STD-557, STD-561: header separator escapes, json variable bytes and the Windows NUL device
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [CommandLine/Output/Curl.Output.UnitLibrary/WriteOutTemplateRenderer.cs, CommandLine/Cli/Curl.Cli.UnitLibrary/VariableFunctions.cs, CommandLine/Cli/Curl.Cli.UnitLibrary/CommandLineParser.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-23
---
# BL-7045 — Fix fitness findings STD-556, STD-557, STD-561: header separator escapes, json variable bytes and the Windows NUL device

## Goal

Findings STD-556, STD-557, STD-561 from the outside fitness review of 2026-12-21T1902 no longer reproduce. They are one task because each is a small, Low difference in a related area (Stewart, 2026-12-10: merge the Low findings into clusters).

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The findings, verbatim:

### STD-556: The `%header{name:all:separator}` separator is not unescaped

- **Severity:** Low. **Confidence:** Confirmed. **Platform:** both.
- **Set-up:** server sends `X-M: 1` and `X-M: 2`.
- **Repro:** `curl -s -o o -w '%header{x-m:all:\n}' http://127.0.0.1:P/`
- **Expected:** `1`, newline, `2`.
- **Actual:** the literal text `1\n2`. `\t` has the same fault.
- **Source:** `CommandLine/Output/Curl.Output.UnitLibrary/WriteOutTemplateRenderer.cs`.
- **Acceptance:** `\n` and `\t` are written as newline and tab.

### STD-557: `{{x:json}}` leaves invalid UTF-8 bytes unescaped

- **Severity:** Low. **Confidence:** Confirmed. **Platform:** both. New in 8.24.0; 8.23.0 behaves like the port.
- **Repro:** `printf '\377\376' > f; curl -s --variable x@f --expand-data '{{x:json}}' http://127.0.0.1:P/`
- **Expected body:** `\u00ff\u00fe`.
- **Actual body:** raw bytes FF FE. Valid UTF-8 is equal.
- **Source:** `CommandLine/Cli/Curl.Cli.UnitLibrary/VariableFunctions.cs`, `JsonQuote`.
- **Acceptance:** the body is the 12 ASCII characters above.

### STD-561: Windows `NUL` is not treated as the null device by some options

- **Severity:** Low. **Confidence:** Confirmed. **Platform:** Windows.
- **Repro 1:** `curl -sS --netrc-file NUL http://127.0.0.1:P/` (also `nul:`, `\\.\NUL` and `--cacert NUL`). Expected: exit 0. Actual: `curl: The file 'NUL' provided to --netrc-file does not exist`, exit 2.
- **Repro 2:** `curl -sS --xattr -o NUL http://127.0.0.1:P/`. Expected: no file. Actual: creates an empty file really named `NUL`, which Explorer cannot easily delete. Plain `-o NUL` is correct.
- **Repro 3:** `curl -sS --create-dirs -o NUL/x/y http://127.0.0.1:P/`. Expected: exit 23. Actual: creates a folder named `NUL`, exit 0.
- **Source:** `CommandLine/Cli/Curl.Cli.UnitLibrary/CommandLineParser.cs`, `PathExistsFollowingLinks` (repro 1). Repros 2 and 3 not located.
- **Acceptance:** exit codes as expected, and no `NUL` file or folder appears.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-556's acceptance check holds on the platforms it names.
- [x] STD-557's acceptance check holds on the platforms it names.
- [x] STD-561's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- 2026-12-23 (session lane 1): fixed. Causes: the `%header{...:all:}` separator only had `\}` read; `{{x:json}}` passed bytes from 0x80 through unchecked; .NET's file APIs do not see `NUL`, so the parser's existence check, `--create-dirs` and `--xattr` treated it as a file (new `Curl.Cli.WindowsNullDevice`). Measured against curl 8.24.0 (Windows) and matched with the built curl. STD-556 and STD-557 pinned by platform-neutral tests; the null device rules take the platform as a parameter.

## Log

- 2026-12-21: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: dc331dce 504d2f0c 61de52b8 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51294834565 passed on Windows, Linux and quality; macOS tests are skipped
