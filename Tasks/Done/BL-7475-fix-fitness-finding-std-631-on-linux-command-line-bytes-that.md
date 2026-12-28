---
id: BL-7475
title: Fix fitness finding STD-631: on Linux command-line bytes that are not UTF-8 are replaced
priority: Medium
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/RawCommandLineArguments.cs, CommandLine/Cli/Curl.Cli.UnitLibrary]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7475 — Fix fitness finding STD-631: on Linux command-line bytes that are not UTF-8 are replaced

## Goal

STD-631 from the outside fitness review of 2026-12-27T1135 no longer reproduce: Curl behaves as each acceptance check states.

## Context

From the outside fitness review of 2026-12-27T1135 (https://github.com/StewartScottRogers/Surly/blob/5925683054e5d7a06298bad8788d767ca3562360/DockerServerTests/reports/Curl-Fitness-Review-2026-12-27T1135.md), run against commit `0de3079344` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Stewart asked for its findings to be filed and worked, as Surly's message of 2026-12-27 says. STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Schannel-only text was judged against Windows' own curl 8.23.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Conformance/Known-Upstream-Curl-Defects.md` instead (ADR-1611). EXT- findings are judged against their specification, not against curl.

Check first that it still reproduces on the current branch, which has fixes the reviewed build lacks. `P` and `U` stand for a free local port and a server's URL. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. Test only against servers on this computer.

The findings, verbatim:

### STD-631 [Medium] (new): Linux: command-line bytes that are not UTF-8 are replaced by U+FFFD (or the file is not found) in many options

- Confidence: Confirmed
- Protocol/area: command line, Linux (argv handling)
- Repro: `N="$(printf 'a\351b')"; printf data > "$N"; curl -sS -d "@$N" U/x` ; `curl -sS -T "$N" U/up/` ; `curl -sS -G -d "q=$N" U/x` ; `curl -sS -F "n=$N" U/x` ; `curl -sS --hsts "$N" U/x; ls | od -c` ; `V="$N" curl -sS --variable %V --expand-data '{{V}}' U/x`
- Expected (refcurl): the byte E9 is used unchanged: the file is read, `PUT /up/a%E9b`, `GET /x?q=a\xE9b`, the part body is `a\xE9b`, the file is written as `a\351b`.
- Actual:
  - "Failed to open a<U+FFFD>b", exit 26, nothing sent: `-d @`, `--data-ascii @`, `--json @`, `--data-urlencode n@`, `--url-query @`, `--variable x@`, `-H @`, `--proxy-header @`, `-w @`, `-K`.
  - "The file ... does not exist", exit 2: `--netrc-file`, `--cacert`.
  - Silently wrong, exit 0: `-T` requests `PUT /up/a%EF%BF%BDb`; `-G -d`, `-F n=value`, `--form-string`, and `--variable %V` send EF BF BD; `-r` sends `?`.
  - Written under another name (EF BF BD), exit 0: `-c`, `--hsts`, `--alt-svc`, `--etag-save`, `--trace-ascii`, `--stderr`, `--libcurl`.
  - `-d value`, `-H value`, `-u`, `-o`, `-D`, `-F n=@file` are correct.
- Likely location: Hosts/Curl/Curl.Console/RawCommandLineArguments.cs keeps the bytes as lone surrogates (ADR-0697, ADR-0909), but the file-opening and several body/query paths then encode them with plain UTF-8.
- Acceptance check: all the repros give the same request bytes, file names and exit codes as refcurl.

The `touches` above are the review's likely source files, or the nearest match where it named none; widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-631's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

- 2026-12-27: Fixed off Windows: non-UTF-8 command-line and environment bytes reach file names and the wire (ADR-2007). Linux, curl 8.24.0: every option in the review's list, as file name or value, gives the same exit, files and request bytes. The one difference seen, --libcurl's SSH_KNOWNHOSTS line, appears with a plain UTF-8 path too.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 5ebdca16 1f86c427 722cb6df c271975f 5b435bc9.
- 2026-12-27: Doing -> Done. CI run 52229909967 passed
