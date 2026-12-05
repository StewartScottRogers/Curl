---
id: BL-6398
title: Fix fitness finding STD-292: `--no-clobber` tries one number more than curl 8.23.0
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Hosts/Curl/Curl.Console/NoClobberFileName.cs, Hosts/Curl/Curl.Console.UnitTests/NoClobberLastNumberTests.cs]
requirement: none
created: 2026-12-04
completed: 2026-12-05
---
# BL-6398 — Fix fitness finding STD-292: `--no-clobber` tries one number more than curl 8.23.0

## Goal

STD-292 from the outside fitness review of 2026-12-04T2128 no longer reproduces: `--no-clobber` tries one number more than curl 8.23.0. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-04T2128 (`Documentation/Reviews/Curl-Fitness-Review-2026-12-04T2128.md`, finding `STD-292`), run against commit `10825506c7` (the ADR-1540 folder-move merge) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528).

In the finding, .NET is this Curl; REF1 is Windows' own `C:\Windows\System32\curl.exe` 8.23.0 unless the finding names another reference (REF2 Git for Windows `curl.exe` 8.22.0, REF3 WSL Ubuntu curl 8.18.0). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Source paths in the finding use the nested layout of ADR-1540. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (2 runs) · **Area:** output files
- **Repro (Windows):** create `a.txt` and `a-1.txt` … `a-9998.txt`, then `curl -sS --no-clobber -o a.txt -w "%{filename_effective}" http://127.0.0.1:P/uuid`.
- **Expected (REF1 8.23.0):** `curl: (23) client returned ERROR on write of 53 bytes`, exit 23 (curl's loop `next_num < MAX_CLOBBER_ATTEMPTS (9999)` stops at 9998).
- **Actual (.NET):** writes `a-9999.txt`, exit 0. With 1–9997 present both write `a-9998.txt`.
- **Likely location:** `Hosts/Curl/Curl.Console/NoClobberFileName.cs`, `LastNumber = 9999` (should be 9998).
- **Acceptance check:** with `a-1.txt` … `a-9998.txt` present, the repro exits 23 and creates no `a-9999.txt`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] with `a-1.txt` … `a-9998.txt` present, the repro exits 23 and creates no `a-9999.txt`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Hosts/Curl/Curl.Console.UnitTests/NoClobberLastNumberTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Measured 2026-12-05 with System32 curl 8.23.0: with a.txt and a-1..a-9998.txt present, `--no-clobber -o a.txt` prints `curl: (23) client returned ERROR on write of 5 bytes`, filename_effective `a-9998.txt`, exit 23, no a-9999.txt. Curl now tries 1..9998 (CURL_MAX_CLOBBER=N now tries 1..N-1, as upstream max_num).


## Log

- 2026-12-04: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: ef54fd60 bc70a8d7 06ae493a efc6e1b7.
- 2026-12-05: Doing -> Done. --no-clobber stops at a-9998 and exits 23, as curl 8.23.0
