---
id: BL-7473
title: Fix fitness findings STD-629, STD-632: on Linux a closed stderr or stdout ends every transfer
priority: Medium
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/Program.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7473 — Fix fitness findings STD-629, STD-632: on Linux a closed stderr or stdout ends every transfer

## Goal

STD-629, STD-632 from the outside fitness review of 2026-12-27T1135 no longer reproduce: Curl behaves as each acceptance check states.

## Context

From the outside fitness review of 2026-12-27T1135 (https://github.com/StewartScottRogers/Surly/blob/5925683054e5d7a06298bad8788d767ca3562360/DockerServerTests/reports/Curl-Fitness-Review-2026-12-27T1135.md), run against commit `0de3079344` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Stewart asked for its findings to be filed and worked, as Surly's message of 2026-12-27 says. STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Schannel-only text was judged against Windows' own curl 8.23.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Conformance/Known-Upstream-Curl-Defects.md` instead (ADR-1611). EXT- findings are judged against their specification, not against curl.

Check first that it still reproduces on the current branch, which has fixes the reviewed build lacks. `P` and `U` stand for a free local port and a server's URL. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. Test only against servers on this computer.

The findings, verbatim:

### STD-629 [Medium] (new): Linux: with stderr closed (`2>&-`) curl does nothing and exits 2; with stdout closed it exits 23

- Confidence: Confirmed (several runs, Linux)
- Protocol/area: command-line host, standard streams (every protocol)
- Repro: any HTTP server on port P. `curl -sS http://127.0.0.1:P/a 2>&- ; echo $?` ; `curl -sS -o out http://127.0.0.1:P/a 2>&- ; echo $?; ls out` ; `curl -sS http://127.0.0.1:P/a >&- ; echo $?`
- Expected (curl 8.24.0, which opens /dev/null on any missing fd 0-2): body on stdout (or in `out`), exit 0; for `>&-` exit 0 with no message.
- Actual: with `2>&-`: no request is sent to the server, no output, no `out` file, exit 2. The same with `-s`, without `-s`, and with `</dev/null`. (With both `<&-` and `2>&-` it works.) With `>&-`: `curl: Failed writing body` / `curl: (23) Failure writing output to destination, passed N returned 0`, exit 23; `-i >&-` and `-w ... >&-` likewise.
- Likely location: Hosts/Curl/Curl.Console start-up (no equivalent of curl's main_checkfds; fd 2 is then taken by another descriptor or the stderr stream fails to open).
- Acceptance check: the three commands exit 0; the first prints the body and the second writes `out`.

### STD-632 [Medium] (new): Linux: with stderr closed (`2>&-`) every transfer fails with exit 2 and nothing is downloaded; with stdout closed it exits 23

- Confidence: Confirmed (repeated)
- Protocol/area: command line, standard descriptors, Linux
- Repro: `curl -s -o f U/x 2>&-; echo $?; ls f` ; `curl -s U/x 2>&-; echo $?` ; `curl -sS U/x >&-; echo $?`
- Expected (refcurl): exit 0, `f` holds the body (curl opens /dev/null on any closed standard descriptor).
- Actual: `2>&-`: exit 2, no body, no file `f` (also with `-sS` and with no options). `>&-` without `-o`: `curl: Failed writing body`, exit 23 (refcurl 0).
- Likely location: program start-up (Hosts/Curl/Curl.Console/Program.cs); closed descriptors 0-2 are not replaced with /dev/null, so a later open or console set-up gets them or fails.
- Acceptance check: the first repro exits 0 and `f` holds the body; the third exits 0.

The `touches` above are the review's likely source files, or the nearest match where it named none; widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-629's acceptance check holds on the platforms it names.
- [x] STD-632's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

- 2026-12-27: Fixed off Windows: closed descriptors 0-2 get /dev/null as curl's main_checkfds, by StandardDescriptorReopening (execv after putting /dev/null on the numbers the runtime took; ADR-2007). Linux, curl 8.24.0: all 8 combinations of closed descriptors over 12 command shapes (-o, -O, -v, -w, --stderr, -T -, -d @-, --config -, -D, --trace-ascii, meter) match 92 of 96; the other 4 differ only in the meter's measured speed. macOS not measured. BL-7504 does not fall out: nothing about a failing write to an open stdout changed.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 9d7ddb15 cb6264d0 1f86c427 722cb6df c271975f 5b435bc9.
- 2026-12-27: Doing -> Done. CI run 52229909967 passed
