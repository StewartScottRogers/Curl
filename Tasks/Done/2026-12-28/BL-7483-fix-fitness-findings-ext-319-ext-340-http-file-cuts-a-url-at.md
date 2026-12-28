---
id: BL-7483
title: Fix fitness findings EXT-319, EXT-340: --http-file cuts a URL at a space, expands globs and misses common forms
priority: Medium
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/HttpFile/Curl.Extension.HttpFile.UnitLibrary]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7483 — Fix fitness findings EXT-319, EXT-340: --http-file cuts a URL at a space, expands globs and misses common forms

## Goal

EXT-319, EXT-340 from the outside fitness review of 2026-12-27T1135 no longer reproduce: Curl behaves as each acceptance check states.

## Context

From the outside fitness review of 2026-12-27T1135 (https://github.com/StewartScottRogers/Surly/blob/5925683054e5d7a06298bad8788d767ca3562360/DockerServerTests/reports/Curl-Fitness-Review-2026-12-27T1135.md), run against commit `0de3079344` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Stewart asked for its findings to be filed and worked, as Surly's message of 2026-12-27 says. STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Schannel-only text was judged against Windows' own curl 8.23.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Conformance/Known-Upstream-Curl-Defects.md` instead (ADR-1611). EXT- findings are judged against their specification, not against curl.

Check first that it still reproduces on the current branch, which has fixes the reviewed build lacks. `P` and `U` stand for a free local port and a server's URL. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. Test only against servers on this computer.

The findings, verbatim:

### EXT-319 [Medium] (new): `--http-file` truncates a URL at its first space and expands `{}`/`[]` as curl globs, so the request hits other resources with exit 0

- Confidence: Confirmed
- Protocol/area: --http-file
- Repro: (server logs request lines)
  a. file `DELETE http://127.0.0.1:P/files/report [old]` ; `curl -sS --http-file s.http`
  b. file `DELETE http://127.0.0.1:P/search?name=John Smith&all=false`
  c. file `DELETE http://127.0.0.1:P/items/{b,c}`
- Expected: the URL written in the file is requested as written (REST Client treats only a trailing `HTTP/x` as the version), or the file is refused.
- Actual: exit 0 each time. a. `DELETE /files/report`. b. `DELETE /search?name=John` (the rest of the query is gone). c. two requests, `DELETE /items/b` and `DELETE /items/c`. `?a=1[1]{b,c}` fails with `(3) bad range in position ...`.
- Likely location: HttpFile request-line parser and HttpFileRequest (the URL is passed as a globbed curl URL; should pass --globoff and keep the whole URL).
- Acceptance check: a, b send the full (percent-encoded) target or exit non-zero; c sends one request for `/items/%7Bb,c%7D` (or `{b,c}`).

### EXT-340 [Low] (new): `--http-file` does not read three common REST Client forms: `GET /path` with `Host:`, `Authorization: Basic user pass`, and `&` continuation lines of a form body

- Confidence: Confirmed
- Protocol/area: --http-file
- Repro: `curl -sS --http-file f.http` with (a) `GET /x HTTP/1.1` + `Host: 127.0.0.1:P`; (b) `Authorization: Basic user pass`; (c) Content-Type x-www-form-urlencoded and body lines `a=1` / `&b=2`.
- Expected: the REST Client meaning (the help says it runs REST Client files): a. GET http://127.0.0.1:P/x; b. Basic base64(user:pass); c. body `a=1&b=2`.
- Actual: a. `(3) URL rejected: No host present`; b. `Basic user pass` sent literally (server would answer 401); c. body `a=1\n&b=2` sent, exit 0.
- Likely location: HttpFile parser.
- Acceptance check: the three files send the expected requests.

The `touches` above are the review's likely source files, or the nearest match where it named none; widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-319's acceptance check holds on the platforms it names.
- [x] EXT-340's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

- GitHub check 52221913645 passed (all jobs, gates included).
- EXT-319: the URL goes to curl with --globoff, spaces as %20; only a trailing HTTP/x is taken off, before variables are substituted. What cannot be a request line is refused (exit 2) with file and line.
- EXT-340: path + Host, Basic user pass / user:pass, & lines of a form body. Amended ADR-1073.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 21688b8d 1e5953dc 1f86c427 722cb6df c271975f 5b435bc9.
- 2026-12-27: Doing -> Done. CI run 52225098129 passed
