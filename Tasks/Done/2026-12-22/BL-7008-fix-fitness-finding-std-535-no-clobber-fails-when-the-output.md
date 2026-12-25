---
id: BL-7008
title: Fix fitness finding STD-535: `--no-clobber` fails when the output name is an existing directory
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/DeferredOutputFileStream.cs, Hosts/Curl/Curl.Console/CurlCommandRunner.OutputFileTransfer.cs, Hosts/Curl/Curl.Console/Internals.md, Hosts/Curl/Curl.Console.UnitTests/NoClobberDirectoryNameTests.cs, CommandLine/Cli/Curl.Cli.UnitLibrary/CurlAiHelpText.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-7008 — Fix fitness finding STD-535: `--no-clobber` fails when the output name is an existing directory

## Goal

Finding STD-535 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-535: `--no-clobber` fails when the output name is an existing directory

- **Severity:** Medium. **Confidence:** Confirmed on Linux; not checked on Windows.
- **Repro:** `mkdir d; curl -sS --no-clobber -o d http://127.0.0.1:P/`. Also `--no-clobber -OJ http://127.0.0.1:P/d`.
- **Expected:** exit 0, body saved to `d.1`.
- **Actual:** `curl: (23) client returned ERROR on write of 79 bytes`, exit 23, nothing saved.
- **Source:** `Hosts/Curl/Curl.Console/NoClobberFileName.cs`, `DeferredOutputFileStream.cs`.
- **Acceptance:** both forms save `d.1` with exit 0.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-535's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Still reproduced off Windows. Cause: `--no-clobber` numbered on only for `AlreadyExists`, and an exclusive create of a directory answers `IsDirectory`. Off Windows a directory is now a taken name (curl 8.24.0's `tool_cb_wrt.c` numbers on `EEXIST` or `EISDIR`; measured with curl 8.18.0 on WSL). On Windows curl 8.23.0 exits 23 at a directory, so Curl keeps doing that. Published linux-x64 binary saves `d.1`, exit 0. No ADR: curl's behaviour.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: e061b77f be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51206707894 passed on Windows, Linux and quality; macOS had no runner yet
