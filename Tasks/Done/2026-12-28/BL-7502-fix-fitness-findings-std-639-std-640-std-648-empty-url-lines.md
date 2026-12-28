---
id: BL-7502
title: Fix fitness findings STD-639, STD-640, STD-648: empty url lines in .curlrc, --retry-all-errors before a connection, and conn_id of a file
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [CommandLine/Cli/Curl.Cli.UnitLibrary, Hosts/Curl/Curl.Console, Original/Protocols/File/Curl.Original.Protocol.File.UnitLibrary/FileProtocolHandler.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-28
---
# BL-7502 — Fix fitness findings STD-639, STD-640, STD-648: empty url lines in .curlrc, --retry-all-errors before a connection, and conn_id of a file

## Goal

STD-639, STD-640, STD-648 from the outside fitness review of 2026-12-27T1135 no longer reproduce: Curl behaves as each acceptance check states.

## Context

From the outside fitness review of 2026-12-27T1135 (https://github.com/StewartScottRogers/Surly/blob/5925683054e5d7a06298bad8788d767ca3562360/DockerServerTests/reports/Curl-Fitness-Review-2026-12-27T1135.md), run against commit `0de3079344` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Stewart asked for its findings to be filed and worked, as Surly's message of 2026-12-27 says. STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Schannel-only text was judged against Windows' own curl 8.23.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Conformance/Known-Upstream-Curl-Defects.md` instead (ADR-1611). EXT- findings are judged against their specification, not against curl.

Check first that it still reproduces on the current branch, which has fixes the reviewed build lacks. `P` and `U` stand for a free local port and a server's URL. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. Test only against servers on this computer.

The findings, verbatim:

### STD-639 [Low] (new): A `url = ""` or `expand-url = "..."` line that expands to nothing in .curlrc does not stop the run

- Confidence: Confirmed
- Protocol/area: .curlrc, Windows and Linux
- Repro: `mkdir rc; printf 'url = ""\n' > rc/.curlrc; CURL_HOME=$PWD/rc curl -sS U/x; echo $?` (also `expand-url = "{{V}}"` with V not set)
- Expected (refcurl): the warning, then `curl: (2) no URL specified`, the "try" line, exit 2, no request.
- Actual: the warning `config file option 'url' blank argument where content is expected`, then the command-line URL is fetched, exit 0.
- Likely location: default-config reading in CommandLine/Cli/Curl.Cli.UnitLibrary (not traced).
- Acceptance check: exit 2 and no request.

### STD-640 [Low] (new): `--retry-all-errors` does not retry errors raised before a connection is made

- Confidence: Confirmed
- Protocol/area: --retry, Windows
- Repro: `curl -sS --retry 1 --retry-all-errors -w '[%{num_retries}|%{exitcode}]' foo://x` ; same with `http://`, `'http://a b/'`, `http://127.0.0.1:99999/`, `-x foo://y U/x`, `--resolve bad U/x`
- Expected (refcurl): the error twice (with the retry warning without -sS), `[1|1]` (`[1|3]`, `[1|7]`, `[1|49]`).
- Actual: one error, no retry, `[0|1]` (`[0|3]`, `[0|7]`, `[0|49]`).
- Likely location: the retry loop in Hosts/Curl/Curl.Console is entered only for performed transfers (not traced).
- Acceptance check: `num_retries` is 1 in each case.

### STD-648 [Low] (new): A `file://` open failure reports `%{conn_id}` 0 and shifts later connection ids

- Confidence: Confirmed
- Protocol/area: file, write-out
- Repro: `curl -sS -w '%{conn_id} %{xfer_id}|' file:///nonexist ftp://127.0.0.1:P/f`
- Expected (8.24.0): `-1 0|` then the file and `0 1|`.
- Actual: `0 0|` then `1 1|`.
- Likely location: file handler / connection id assignment in the runner.
- Acceptance check: same output as curl.

The `touches` above are the review's likely source files, or the nearest match where it named none; widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-639's acceptance check holds on the platforms it names.
- [x] STD-640's acceptance check holds on the platforms it names.
- [x] STD-648's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

- STD-639: a blank `url` in `.curlrc` ends that group's URLs, so later ones, on the command line too, are dropped and the groups after the next are not run.
- STD-640: ADR-2010. Refusals the tool makes at set-up (`-G`, `-T` and `-O` on a bad URL, `--interface`, `-U`) are not retried and print -1 for `%{conn_id}` and `%{xfer_id}`.
- STD-648: a `file://` source that does not open takes no `%{conn_id}`. A transfer whose redirect leads to a refused URL keeps the number of the connection that answered it.

Commit 76405af97a; the whole CI run passed before the last rebase (run 52248704094).

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 9a9e89dc f1cf89e9 bc16dbbb 1f86c427 722cb6df c271975f 5b435bc9.
- 2026-12-28: Doing -> Done. CI run 52255259873 passed
