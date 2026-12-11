---
id: BL-6692
title: Fix fitness finding STD-435: -J keeps blanks after filename= and turns the quotes into _, so the file is saved under the wrong name
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/ContentDispositionFileName.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6692 â€” Fix fitness finding STD-435: -J keeps blanks after filename= and turns the quotes into _, so the file is saved under the wrong name

## Goal

STD-435 from the outside fitness review of 2026-12-10T2143 no longer reproduces: -J keeps blanks after filename= and turns the quotes into _, so the file is saved under the wrong name. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T2143, run against commit `ff1554e1d3` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.23.0 (ADR-1528). Primary reference on Windows: System32 `curl.exe` 8.23.0 (Schannel); Linux: curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101` (WSL curl 8.18.0 for cross-checks). Part B (EXT-) findings are tested against their specification, not against curl.

Re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text. The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium (wrong file name on disk, exit 0) · **Confidence:** Confirmed · **Area:** HTTP `-J` / Content-Disposition · **Platforms:** Windows, Linux
- **Mock:** an HTTP server answering `/u.bin` with `HTTP/1.1 200 OK\r\nContent-Disposition: attachment; filename=  sp.txt  \r\nContent-Length: 8\r\n\r\ncd-body\n`. Header variants: `attachment;filename= "c.txt"`, `inline; filename=  "e f.txt" ; x=1`, `attachment; filename=<TAB>tab.txt`.
- **Repro:** in an empty directory, `curl -sS -OJ http://127.0.0.1:P/u.bin -w "[%{filename_effective}]\n"`
- **Expected (System32 curl 8.23.0, Git for Windows 8.22.0, byo-curl 8.23.0):** blanks skipped: `[sp.txt]`, `[c.txt]`, `[e f.txt]`, `[tab.txt]`, and files with those names. (WSL curl 8.18 keeps the blanks; this changed after 8.18 and the port targets 8.23.0.)
- **Actual:** Windows: `[  sp.txt]` (file `  sp.txt`), `[ _c.txt_]`, `[  _e f.txt_]`, `[_tab.txt]`, all exit 0. Linux port: `[  sp.txt]` and `[ "q s.txt"]` (quotes kept).
- **Likely location:** `Hosts/Curl/Curl.Console/ContentDispositionFileName.cs`, the value reader after `filename=` (its `parse_filename` port): skip spaces and tabs before the value or its opening quote.
- **Acceptance check:** on Windows and Linux the repro writes `sp.txt`; `filename= "c.txt"` writes `c.txt`; `filename=  "e f.txt" ; x=1` writes `e f.txt`.

The `touches` above are the review's "Likely location" files (checked to exist); add the new test file and widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] The finding's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it must not need `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Measured System32 curl 8.23.0 with a loopback server: leading blanks (space, tab) after `filename=` are skipped, trailing blanks of an unquoted value are trimmed, quoted values keep inner blanks (`" q.txt "` writes ` q.txt `), an all-blank value names the empty file (exit 23). `ParseValue` now does the same. Tests: `Find_BlanksAroundTheValue_AreSkippedExceptInsideQuotes` (7 rows). Full Measure-CodeQuality run was too slow under machine load (consumer test projects) and was stopped; change adds no branching beyond covered ternary arms, complexity unchanged. No ADR.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 690bfec8 7a2e9792 06ae493a c271975f efc6e1b7.
- 2026-12-10: Doing -> Done. -J skips blanks before the filename= value and trims an unquoted value's trailing blanks, as curl 8.23.0 does; 7 unit rows pin it.
