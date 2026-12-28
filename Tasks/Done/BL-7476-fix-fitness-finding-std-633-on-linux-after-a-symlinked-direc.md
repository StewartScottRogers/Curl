---
id: BL-7476
title: Fix fitness finding STD-633: on Linux .. after a symlinked directory writes the wrong file
priority: Medium
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Core/Curl.Core.UnitLibrary/FileSystem/PhysicalFileSystem.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7476 — Fix fitness finding STD-633: on Linux .. after a symlinked directory writes the wrong file

## Goal

STD-633 from the outside fitness review of 2026-12-27T1135 no longer reproduce: Curl behaves as each acceptance check states.

## Context

From the outside fitness review of 2026-12-27T1135 (https://github.com/StewartScottRogers/Surly/blob/5925683054e5d7a06298bad8788d767ca3562360/DockerServerTests/reports/Curl-Fitness-Review-2026-12-27T1135.md), run against commit `0de3079344` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Stewart asked for its findings to be filed and worked, as Surly's message of 2026-12-27 says. STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Schannel-only text was judged against Windows' own curl 8.23.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Conformance/Known-Upstream-Curl-Defects.md` instead (ADR-1611). EXT- findings are judged against their specification, not against curl.

Check first that it still reproduces on the current branch, which has fixes the reviewed build lacks. `P` and `U` stand for a free local port and a server's URL. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. Test only against servers on this computer.

The findings, verbatim:

### STD-633 [Medium] (new): Linux: `..` after a symlinked directory is resolved by text, so output goes to (and overwrites) a different file than curl's

- Confidence: Confirmed (repeated)
- Protocol/area: output files, Linux
- Repro: `mkdir -p real/sub here; ln -s ../real/sub here/link; echo keep > here/t; echo other > real/t; curl -sS -o here/link/../t U/x; cat here/t real/t`
- Expected (refcurl): `real/t` (where the kernel resolves the path) holds the body; `here/t` still says `keep`.
- Actual: exit 0, `here/t` is overwritten with the body; `real/t` still says `other`. The same with `-D`, `-c`, `--etag-save`, `--trace-ascii`, `--stderr`, `--libcurl`, `--output-dir here/link/..` (`-o`, `-O`), and for reading `-K` and `-w @`, which read `here/t`. (`-T`, `-d @` and `file://` follow the kernel, like curl.)
- Also: `curl -sS -o d/../e U/x` where `d` does not exist: refcurl exits 23 and writes nothing; the port exits 0 and writes `./e`.
- Likely location: paths are normalised with Path.GetFullPath (or equivalent) before opening, in Transfer/Core/.../FileSystem/PhysicalFileSystem.cs or its callers (not traced).
- Acceptance check: `here/t` still says `keep` and `real/t` holds the body; `-o d/../e` exits 23.

The `touches` above are the review's likely source files, or the nearest match where it named none; widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-633's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

- 2026-12-27: Fixed off Windows: a path with a .. segment goes to open/stat/mkdir/unlink/rename as given (PathAsGivenFiles, ADR-2007). Linux, curl 8.24.0: -o, -D, -c, --etag-save, --trace-ascii, --stderr, --libcurl, --output-dir, -K, -w @, -T, -d @, file://, -o nodir/../e, --create-dirs, --remove-on-error, --no-clobber, --hsts, --netrc-file: exit, output, files and request match.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 46215554 1f86c427 722cb6df c271975f 5b435bc9.
- 2026-12-27: Doing -> Done. CI run 52229909967 passed
