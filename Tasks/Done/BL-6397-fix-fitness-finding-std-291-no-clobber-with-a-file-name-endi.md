---
id: BL-6397
title: Fix fitness finding STD-291: `--no-clobber` with a file name ending in "." numbers it as if it had an extension
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Hosts/Curl/Curl.Console/NoClobberFileName.cs, Hosts/Curl/Curl.Console.UnitTests/NoClobberTrailingDotTests.cs]
requirement: none
created: 2026-12-04
completed: 2026-12-05
---
# BL-6397 — Fix fitness finding STD-291: `--no-clobber` with a file name ending in "." numbers it as if it had an extension

## Goal

STD-291 from the outside fitness review of 2026-12-04T2128 no longer reproduces: `--no-clobber` with a file name ending in "." numbers it as if it had an extension. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-04T2128 (`Documentation/Reviews/Curl-Fitness-Review-2026-12-04T2128.md`, finding `STD-291`), run against commit `10825506c7` (the ADR-1540 folder-move merge) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528).

In the finding, .NET is this Curl; REF1 is Windows' own `C:\Windows\System32\curl.exe` 8.23.0 unless the finding names another reference (REF2 Git for Windows `curl.exe` 8.22.0, REF3 WSL Ubuntu curl 8.18.0). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Source paths in the finding use the nested layout of ADR-1540. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows and Linux) · **Area:** output files; curl 8.23.0's no-clobber naming
- **Repro:** Linux: `touch a.; curl -s --no-clobber -o a. http://127.0.0.1:P/uuid; ls -A`. Windows: run `curl -s --no-clobber -o x. http://127.0.0.1:P/uuid` twice (Windows drops the trailing dot of the first file).
- **Expected (curl 8.23.0: `i81b4u/byo-curl:8.23.0-2026120101` and REF1):** `a..1` (Linux) and `x..1` (Windows): in curl's `clobber_name` a dot with nothing after it means "no extension", so `.N` is appended.
- **Actual (.NET):** Linux `a-1.`; Windows `x-1`. `.hidden`, `noext`, `a.txt`, `arch.tar.gz` and `d.x/file` all match curl.
- **Likely location:** `Hosts/Curl/Curl.Console/NoClobberFileName.cs`: insert `-N` before the extension only when the dot is not the first character and something follows it.
- **Acceptance check:** the Linux repro lists `a..1`; Windows creates `x..1`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the Linux repro lists `a..1`; Windows creates `x..1`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Hosts/Curl/Curl.Console.UnitTests/NoClobberTrailingDotTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Measured 2026-12-05 with System32 curl 8.23.0 on Windows: running `--no-clobber -o x.` twice leaves `x` and `x..1`. Curl now gives the same (a trailing dot is no extension, so `.N` is appended).


## Log

- 2026-12-04: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 2e48fb16 0939d236 06ae493a efc6e1b7.
- 2026-12-05: Doing -> Done. a name ending in a dot is numbered name..N as curl 8.23.0
