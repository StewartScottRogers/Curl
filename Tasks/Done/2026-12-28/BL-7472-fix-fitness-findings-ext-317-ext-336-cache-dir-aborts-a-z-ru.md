---
id: BL-7472
title: Fix fitness findings EXT-317, EXT-336: --cache-dir aborts a -Z run, and --har and --record miss a hit
priority: Medium
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitLibrary/CacheDirectory.cs, Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitLibrary/HttpCacheTransferHook.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7472 — Fix fitness findings EXT-317, EXT-336: --cache-dir aborts a -Z run, and --har and --record miss a hit

## Goal

EXT-317, EXT-336 from the outside fitness review of 2026-12-27T1135 no longer reproduce: Curl behaves as each acceptance check states.

## Context

From the outside fitness review of 2026-12-27T1135 (https://github.com/StewartScottRogers/Surly/blob/5925683054e5d7a06298bad8788d767ca3562360/DockerServerTests/reports/Curl-Fitness-Review-2026-12-27T1135.md), run against commit `0de3079344` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Stewart asked for its findings to be filed and worked, as Surly's message of 2026-12-27 says. STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Schannel-only text was judged against Windows' own curl 8.23.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Conformance/Known-Upstream-Curl-Defects.md` instead (ADR-1611). EXT- findings are judged against their specification, not against curl.

Check first that it still reproduces on the current branch, which has fixes the reviewed build lacks. `P` and `U` stand for a free local port and a server's URL. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. Test only against servers on this computer.

Do this after the task for EXT-307 and EXT-305, which settles the order of the hooks.

The findings, verbatim:

### EXT-317 [Medium] (new): `-Z` with `--cache-dir` aborts the whole run with exit 2 on Windows when two transfers write the same cache entry

- Confidence: Confirmed (5 of 5 runs)
- Protocol/area: --cache-dir with -Z (also concurrent curl processes sharing one cache directory, by the same code)
- Repro: server: `GET /st` -> 200, `Cache-Control: max-age=0`, `ETag: "s"`, 300000-byte body. `curl -sS -Z --cache-dir cc -o po/1 URL -o po/2 URL ... -o po/60 URL`
- Expected: 60 files of 300000 bytes, exit 0; a cache that cannot be written "leaves the transfer as it was".
- Actual: exit 2, `curl: (2) Access to the path is denied.` or `curl: (2) The process cannot access the file '...\cc\<hash>.entry' because it is being used by another process.`; only about 20-35 of the 60 files are written, some 0 bytes, the rest never created; `*.entry.<guid>.tmp` files are left in the cache directory.
- Likely location: CacheDirectory.WriteAsync / ReadAsync: File.Move(overwrite) and File.ReadAllBytesAsync throw UnauthorizedAccessException or sharing IOException; HttpCacheTransferHook catches only IOException on write and nothing on read.
- Acceptance check: the command exits 0 with 60 complete files and no .tmp files, repeatedly.

### EXT-336 [Low] (new): `--har` and `--record` write nothing for a `--cache-dir` hit

- Confidence: Confirmed
- Protocol/area: --cache-dir with --har / --record
- Repro: `curl -sS --cache-dir cc URL` then `curl -sS --cache-dir cc --har h.har URL`, and `--record rr` likewise (URL answers `Cache-Control: max-age=600`).
- Expected: a HAR with the exchange (or an empty log) and a recording that --replay can use.
- Actual: exit 0, body printed, no h.har file at all; `rr` has no exchange, so a later `--replay rr` fails with exit 7.
- Likely location: hook order around HttpCacheTransferHook.
- Acceptance check: h.har exists; `--replay rr URL` prints the body.

The `touches` above are the review's likely source files, or the nearest match where it named none; widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-317's acceptance check holds on the platforms it names.
- [x] EXT-336's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

- Verified on Windows with the built curl: three rounds of 60 -Z transfers of one 300000-byte resource exit 0 with 60 complete files and no .tmp; a hit writes h.har and a --record that --replay uses. The --har and --record half needed no change beyond the hook order (ADR-2002).
- Gates (2026-12-27): Curl.Api, Curl.Console, Extension.Abstractions and Extension.Composition at 100% line and branch, 0 failing members in a -Library run over 74 test projects with no failure; Extension.HttpCache 100/100, 146 members, 0 failing, worst CRAP 10 after one method was split (measured from its own tests). The solution-wide build and test box is left for CI.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: c76061ae d4589c15 1f86c427 722cb6df c271975f 5b435bc9.
- 2026-12-27: Doing -> Done. CI run 52178844630 passed
