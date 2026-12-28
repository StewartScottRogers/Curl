---
id: BL-7500
title: Fix fitness findings STD-636, STD-637: redirect_url normalisation, and two -F parts that read stdin
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Core/Curl.Core.UnitLibrary/RedirectFollower.cs, Transfer/Core/Curl.Core.UnitLibrary/Multipart]
requirement: none
created: 2026-12-27
completed: 2026-12-28
---
# BL-7500 — Fix fitness findings STD-636, STD-637: redirect_url normalisation, and two -F parts that read stdin

## Goal

STD-636, STD-637 from the outside fitness review of 2026-12-27T1135 no longer reproduce: Curl behaves as each acceptance check states.

## Context

From the outside fitness review of 2026-12-27T1135 (https://github.com/StewartScottRogers/Surly/blob/5925683054e5d7a06298bad8788d767ca3562360/DockerServerTests/reports/Curl-Fitness-Review-2026-12-27T1135.md), run against commit `0de3079344` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Stewart asked for its findings to be filed and worked, as Surly's message of 2026-12-27 says. STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Schannel-only text was judged against Windows' own curl 8.23.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Conformance/Known-Upstream-Curl-Defects.md` instead (ADR-1611). EXT- findings are judged against their specification, not against curl.

Check first that it still reproduces on the current branch, which has fixes the reviewed build lacks. `P` and `U` stand for a free local port and a server's URL. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. Test only against servers on this computer.

The findings, verbatim:

### STD-636 [Low] (new): `%{redirect_url}` is not normalised for a Location with a scheme curl does not support

- Confidence: Confirmed (twice, Windows)
- Protocol/area: redirects, -w
- Repro: server answers `HTTP/1.1 302 x`, `Location: X://Y/Z`, `Content-Length: 0`. `curl -sS -w "%{redirect_url}" http://127.0.0.1:P/`. Also `Location: x://y`, `a:/b`, `foo:/a/b`.
- Expected (curl 8.24.0): `x://Y/Z` (scheme lowercased), `x://y/`, `a://b/`, `foo://a/b`.
- Actual: the header text unchanged: `X://Y/Z`, `x://y`, `a:/b`, `foo:/a/b`.
- Likely location: redirect_url resolution in RedirectFollower / URL normalisation for non-supported schemes.
- Acceptance check: the four values print as curl's.

### STD-637 [Low] (new): Two `-F` parts reading stdin from a file succeed with an empty second part where curl fails with 26

- Confidence: Confirmed (Windows and Linux)
- Protocol/area: HTTP, -F
- Repro: any HTTP server on port P. `echo -n aaa >a; curl -sS -F a=@- -F b=@- http://127.0.0.1:P/ <a; echo $?` (also `-F 'a=<-' -F 'b=<-'`).
- Expected (curl 8.24.0, stdin a regular file): `curl: (26) read error getting mime data`, exit 26, request not completed. (From a pipe curl sends the empty second part, exit 0; the port matches there.)
- Actual: exit 0; the request is sent with `aaa` in part `a` and an empty part `b`.
- Likely location: multipart body builder's stdin part (seekable stdin size is taken per part in curl).
- Acceptance check: the repro exits 26.

The `touches` above are the review's likely source files, or the nearest match where it named none; widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-636's acceptance check holds on the platforms it names.
- [x] STD-637's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

- STD-636: `%{redirect_url}` and `%{url_effective}` print a Location of any scheme up to 40 characters as curl's URL API writes it back: scheme in lower case, credentials left out, percent-encoded host decoded, port without leading zeros, path normalised.
- STD-637: a second `@-` or `<-` part declares the size of the file on standard input and fails the read with exit 26; from a pipe it stays empty, exit 0. `-v` writes `* read error getting mime data` before the connection's end.

The output is the same as curl 8.24.0's on Windows and Linux for the two repros and about 100 more Location values.

Commit 30f5205555; the whole CI run passed before the last rebase (run 52248704094).

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 4f3acf90 52b04005 1f86c427 722cb6df c271975f 5b435bc9.
- 2026-12-28: Doing -> Done. CI run 52255259873 passed
