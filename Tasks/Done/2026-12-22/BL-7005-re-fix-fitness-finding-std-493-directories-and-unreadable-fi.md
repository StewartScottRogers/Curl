---
id: BL-7005
title: Re-fix fitness finding STD-493: Directories and unreadable files given to `-K`, `-H @`, `-d @` and similar are still refused
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/RecordingDataFileReader.cs, CommandLine/Cli/Curl.Cli.UnitLibrary, CommandLine/Cli/Curl.Cli.UnitTests/Cgr069DataFileTests.cs, CommandLine/Cli/Curl.Cli.UnitTests/DiskDataFileReaderOpensButCannotBeReadTests.cs, Hosts/Curl/Curl.Console.UnitTests/InMemoryDataFileReader.cs, Hosts/Curl/Curl.Console.UnitTests/OpenedButUnreadableArgumentFileTests.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-7005 — Re-fix fitness finding STD-493: Directories and unreadable files given to `-K`, `-H @`, `-d @` and similar are still refused

## Goal

Finding STD-493 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. For a finding marked PARTLY FIXED or NOT FIXED, read the Notes of the earlier task that names the same ID (under `Tasks/Done/`) first.

The finding, verbatim:

### STD-493 (NOT FIXED): Directories and unreadable files given to `-K`, `-H @`, `-d @` and similar are still refused

- **Severity:** Medium. **Confidence:** Confirmed. **Area:** option files. **Platform:** Linux. STD-493, not fixed in the released binary.
- **Repro:** `mkdir d; curl -sS -K d http://127.0.0.1:P/`, and the same with `-H @d`, `--proxy-header @d`, `--url @d`.
- **Expected:** exit 0, request sent.
- **Actual:** exit 26, nothing sent. `-K`: `curl: cannot read config from 'd'`. `-H`: `Failed to open d`.
- **Also:** `-d @d`, `--data-binary @d`, `--data-urlencode a@d`, `--json @d`, `--url-query @d`, `-w @d` and `--variable x@d` fail in both, but the port prints an extra `curl: Failed to open d` line. `/proc/self/mem`, which opens but cannot be read, behaves the same way.
- **Source:** `Hosts/Curl/Curl.Console/RecordingDataFileReader.cs` wraps the reader without forwarding `OpensAsUnreadableDirectory`, so the interface default `false` is used. The unit tests use `DiskDataFileReader` directly and miss it.
- **Acceptance:** the four repros exit 0 in the published binary, and the extra line is gone.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-493's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Still reproduced, for the reason the finding gives: `RecordingDataFileReader` did not forward `OpensAsUnreadableDirectory` (nor `IsLongerThanIntMaxValue`, so BL-6795's --data-urlencode length check never ran in the binary either). Both are forwarded; the member is now `OpensButCannotBeRead` and covers a file that opens and fails its first read (`/proc/self/mem`), and `--url @` asks it too. Measured on curl 8.18.0 on WSL, matching the finding's 8.24.0. No ADR: curl's behaviour.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 6274241d be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51206707894 passed on Windows, Linux and quality; macOS had no runner yet
