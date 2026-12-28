---
id: BL-7498
title: Fix fitness finding STD-609: on Windows -LOJ saves a name with unpaired surrogates
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Documentation/Planning/Decisions/ADR-1574-windows-fails-a-j-name-holding-a-non-utf-8-byte-as-curl-8-23-0-does.md, Documentation/Planning/Decisions/ADR-1850-a-j-name-from-location-is-read-as-utf-8-as-a-content-disposition-name-is.md, Hosts/Curl/Curl.Console.UnitTests/Cgr051Tests.cs, Hosts/Curl/Curl.Console.UnitTests/DeferredOutputFileStreamOpenUnderNameTests.cs, Hosts/Curl/Curl.Console.UnitTests/FitnessStd609CodePageTests.cs, Hosts/Curl/Curl.Console/CurlCommandRunner.OutputFileTransfer.cs, Hosts/Curl/Curl.Console/DeferredOutputFileStream.cs, Hosts/Curl/Curl.Console/Internals.md, Hosts/Curl/Curl.Console/RemoteHeaderNameStream.cs, Hosts/Curl/Curl.Console/WindowsAnsiCodePage.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-28
---
# BL-7498 — Fix fitness finding STD-609: on Windows -LOJ saves a name with unpaired surrogates

## Goal

STD-609 from the outside fitness review of 2026-12-27T1135 no longer reproduce: Curl behaves as each acceptance check states.

## Context

From the outside fitness review of 2026-12-27T1135 (https://github.com/StewartScottRogers/Surly/blob/5925683054e5d7a06298bad8788d767ca3562360/DockerServerTests/reports/Curl-Fitness-Review-2026-12-27T1135.md), run against commit `0de3079344` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Stewart asked for its findings to be filed and worked, as Surly's message of 2026-12-27 says. STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Schannel-only text was judged against Windows' own curl 8.23.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Conformance/Known-Upstream-Curl-Defects.md` instead (ADR-1611). EXT- findings are judged against their specification, not against curl.

Check first that it still reproduces on the current branch, which has fixes the reviewed build lacks. `P` and `U` stand for a free local port and a server's URL. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. Test only against servers on this computer.

The findings, verbatim:

### STD-609 [Low] (PARTLY FIXED): Windows: `-LOJ` with non-UTF-8 bytes in Location saves a name holding unpaired UTF-16 surrogates

- Confidence: Confirmed
- Protocol/area: -J, -L, Windows
- Repro: a server answering `302` with `Location: /t/a<byte 80><byte 9F>.txt` (then 200); `curl -sS -LOJ U/u`; list the directory.
- Expected: official refcurl saves `a€Ÿ.txt` (Windows' own curl 8.23 exits 23).
- Actual: exit 0, a file named `a` + U+DC80 + U+DC9F + `.txt`, an invalid UTF-16 name that many tools cannot open. `/b<E9>.txt` gives `b<U+DCE9>.txt`. Linux is now correct.
- Likely location: ADR-0697 byte escape reaching the Windows file name (RedirectLocationFileName / RemoteHeaderNameStream).
- Acceptance check: no surrogate code units in the saved name.

The `touches` above are the review's likely source files, or the nearest match where it named none; widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-609's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

- Done in 522c69ba34, session lane 6, 2026-12-27; ADR-1850 amended, ADR-1574 superseded.
- Cause: each byte that is not UTF-8 was kept as a lone surrogate, which is right on Linux only. On Windows a whole name that is not valid UTF-8 is now read in the ANSI code page, as curl 8.24.0's file call does. Names from both Location and Content-Disposition are covered.
- Run on Windows with the finding's names: no surrogate in the saved names.
- The whole gate run and the tests on Windows and Linux passed on GitHub (run 52241201508).

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: ffa5ce4c 1f86c427 722cb6df c271975f 5b435bc9.
- 2026-12-28: Doing -> Done. CI run 52245980753 passed
