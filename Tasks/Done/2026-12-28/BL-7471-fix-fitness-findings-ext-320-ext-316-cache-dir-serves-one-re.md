---
id: BL-7471
title: Fix fitness findings EXT-320, EXT-316: --cache-dir serves one resource or daemon's answer as another's
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitLibrary/CacheKey.cs, Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitLibrary/CacheableRequest.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7471 — Fix fitness findings EXT-320, EXT-316: --cache-dir serves one resource or daemon's answer as another's

## Goal

EXT-320, EXT-316 from the outside fitness review of 2026-12-27T1135 no longer reproduce: Curl behaves as each acceptance check states.

## Context

From the outside fitness review of 2026-12-27T1135 (https://github.com/StewartScottRogers/Surly/blob/5925683054e5d7a06298bad8788d767ca3562360/DockerServerTests/reports/Curl-Fitness-Review-2026-12-27T1135.md), run against commit `0de3079344` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Stewart asked for its findings to be filed and worked, as Surly's message of 2026-12-27 says. STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Schannel-only text was judged against Windows' own curl 8.23.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Conformance/Known-Upstream-Curl-Defects.md` instead (ADR-1611). EXT- findings are judged against their specification, not against curl.

Check first that it still reproduces on the current branch, which has fixes the reviewed build lacks. `P` and `U` stand for a free local port and a server's URL. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. Test only against servers on this computer.

The findings, verbatim:

### EXT-320 [Medium] (new): `--cache-dir` serves one `--npipe` / `--unix-socket` daemon's answer for another, and for the plain TCP URL

- Confidence: Confirmed (--npipe; --unix-socket is the same key code)
- Protocol/area: --cache-dir with --npipe, --unix-socket
- Repro: two HTTP servers on named pipes `\\.\pipe\a` and `\\.\pipe\b`, each answering `Cache-Control: max-age=600` with its own name.
  `curl -s --cache-dir cc --npipe \\.\pipe\a http://localhost/info`
  `curl -s --cache-dir cc --npipe \\.\pipe\b http://localhost/info`
  `curl -s --cache-dir cc http://localhost/info`
- Expected: daemon B's answer, then whatever TCP localhost says (the socket or pipe names a different server; `http://localhost` is only a placeholder with these options).
- Actual: all three print daemon A's answer, exit 0, without contacting B.
- Likely location: CacheKey / HttpCacheTransferHook.KeyMaterialOf (no socket or pipe path in the key).
- Acceptance check: the second command prints B; the third contacts TCP.

### EXT-316 [Medium] (new): `--cache-dir` keys on the URL, not the request target sent: with `--request-target` or `--path-as-is` one resource's answer is served as another's

- Confidence: Confirmed
- Protocol/area: --cache-dir
- Repro: server echoes the request path, with `Cache-Control: max-age=600`.
  a. `curl -s --cache-dir cc --request-target /admin/secret http://127.0.0.1:P/public` then `curl -s --cache-dir cc http://127.0.0.1:P/public`
  b. fresh cc: `curl -s --cache-dir cc --path-as-is http://127.0.0.1:P/pub/../admin` then `curl -s --cache-dir cc http://127.0.0.1:P/admin` (and the reverse order)
- Expected: the second command requests its own target.
- Actual: a. the second prints `/admin/secret ...`, exit 0, no request. b. the plain `/admin` request prints `/pub/../admin ...`; reverse order, the --path-as-is request prints the cached `/admin`.
- Likely location: CacheableRequest.TargetUri (System.Uri normalizes dot segments; HttpRequestOptions' request target is ignored).
- Acceptance check: the server logs a request for the second command and its own body is printed.

The `touches` above are the review's likely source files, or the nearest match where it named none; widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-320's acceptance check holds on the platforms it names.
- [x] EXT-316's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

- ADR-2002: verified on Windows with the built curl: --request-target and --path-as-is requests are not served as the plain URL or the other way; --npipe daemon b answers b, the plain TCP URL goes to TCP (exit 7, nothing listening), daemon a still hits. --unix-socket is pinned by unit test only.
- Gates (2026-12-27): Curl.Api, Curl.Console, Extension.Abstractions and Extension.Composition at 100% line and branch, 0 failing members in a -Library run over 74 test projects with no failure; Extension.HttpCache 100/100, 146 members, 0 failing, worst CRAP 10 after one method was split (measured from its own tests). The solution-wide build and test box is left for CI.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: da157084 23d3fddc 1f86c427 722cb6df c271975f 5b435bc9.
- 2026-12-27: Doing -> Done. CI run 52178844630 passed
