---
id: BL-7504
title: Fix fitness finding STD-642: on Linux exit codes differ when stdout cannot be written
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console]
requirement: none
created: 2026-12-27
completed: 2026-12-28
---
# BL-7504 — Fix fitness finding STD-642: on Linux exit codes differ when stdout cannot be written

## Goal

STD-642 from the outside fitness review of 2026-12-27T1135 no longer reproduce: Curl behaves as each acceptance check states.

## Context

From the outside fitness review of 2026-12-27T1135 (https://github.com/StewartScottRogers/Surly/blob/5925683054e5d7a06298bad8788d767ca3562360/DockerServerTests/reports/Curl-Fitness-Review-2026-12-27T1135.md), run against commit `0de3079344` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Stewart asked for its findings to be filed and worked, as Surly's message of 2026-12-27 says. STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Schannel-only text was judged against Windows' own curl 8.23.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Conformance/Known-Upstream-Curl-Defects.md` instead (ADR-1611). EXT- findings are judged against their specification, not against curl.

Check first that it still reproduces on the current branch, which has fixes the reviewed build lacks. `P` and `U` stand for a free local port and a server's URL. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. Test only against servers on this computer.

Do this after the task for STD-629 and STD-632.

The findings, verbatim:

### STD-642 [Low] (new): Linux: different exit codes and texts when stdout cannot be written

- Confidence: Confirmed
- Protocol/area: stdout errors, Linux
- Repro: `curl -V >/dev/full; echo $?` ; `curl --help >/dev/full; echo $?` ; `curl -sS U/x >/dev/full` (short body) ; `curl -sS -D - U/x >/dev/full`
- Expected (refcurl): 0 and silent for `-V` and `--help`; `curl: (23) Failure writing output to destination, passed 11 returned 0`; `-D -`: one `(23) Failure writing output ... passed 17 returned 0` line.
- Actual: `curl: (2) No space left on device`, exit 2 for `-V`/`--help`; `curl: Failed writing body` with no `(23)` line; `-D -`: `curl: Failed writing headers to -` plus `curl: (23) client returned ERROR on write of 17 bytes`.
- Likely location: console output paths in Hosts/Curl/Curl.Console.
- Acceptance check: exit codes and stderr equal refcurl.

The `touches` above are the review's likely source files, or the nearest match where it named none; widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-642's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

Session lane 5, 2026-12-27. Matched against curl 8.24.0 (glibc): 164 of 168 cases over /dev/full, a closed pipe, a full
4 KiB tmpfs and a read-only descriptor; the 4 left are the progress meter's average speed (timing). GitHub check PASSED.

First box unticked: STD-642's expected lines for a body shorter than the stdio buffer (`-sS`, `-D -`) come from the musl
builds; glibc curl prints what Curl prints. Kept glibc (ADR-2014). Its other rows (`-V`, `--help`, exit codes) hold.

- 2026-12-28, STD-642's criterion ticked by the coordinating session as an accepted deviation, not as met: the text for a failed write of a short body follows glibc curl, not the musl builds the review measured (ADR-2014). The build and fast tests passed in CI run 52245980753.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 15d4e27e 1f86c427 722cb6df c271975f 5b435bc9.
- 2026-12-28: Doing -> Done. Fixed; the short-body text follows glibc curl by decision (ADR-2014). CI run 52245980753 passed.
