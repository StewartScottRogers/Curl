---
id: BL-7464
title: Fix fitness findings EXT-307, EXT-305: a --cache-dir hit skips verification and does not follow a redirect
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitLibrary/HttpCacheTransferHook.cs, Extended/Composition/Curl.Extension.Composition.UnitLibrary]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7464 — Fix fitness findings EXT-307, EXT-305: a --cache-dir hit skips verification and does not follow a redirect

## Goal

EXT-307, EXT-305 from the outside fitness review of 2026-12-27T1135 no longer reproduce: Curl behaves as each acceptance check states.

## Context

From the outside fitness review of 2026-12-27T1135 (https://github.com/StewartScottRogers/Surly/blob/5925683054e5d7a06298bad8788d767ca3562360/DockerServerTests/reports/Curl-Fitness-Review-2026-12-27T1135.md), run against commit `0de3079344` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Stewart asked for its findings to be filed and worked, as Surly's message of 2026-12-27 says. STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Schannel-only text was judged against Windows' own curl 8.23.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Conformance/Known-Upstream-Curl-Defects.md` instead (ADR-1611). EXT- findings are judged against their specification, not against curl.

Check first that it still reproduces on the current branch, which has fixes the reviewed build lacks. `P` and `U` stand for a free local port and a server's URL. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. Test only against servers on this computer.

The findings, verbatim:

### EXT-307 [High] (new): A `--cache-dir` hit is written without `--checksum` or `--sigstore-bundle` verification, exit 0

- Confidence: Confirmed
- Protocol/area: --cache-dir with --checksum / --sigstore-bundle
- Repro: server: `GET /target` -> 200, `Cache-Control: max-age=600`, body `TARGET\n`. `SHA` = SHA-256 of a DIFFERENT file.
  `curl -sS --cache-dir cc URL -o o0`
  `curl -sS --cache-dir cc --checksum sha256:SHA URL -o o -w '%{http_code}\n'`
  Sigstore: `curl -sS --cache-dir cc --sigstore-bundle bundle.json --sigstore-key pub.pem URL` with `bundle.json` = `{}` and any EC public key.
- Expected: exit 61 (checksum), and a sigstore failure, as without the cache.
- Actual: both print/write the body, exit 0, `200`. Without --cache-dir the same commands give `(61) checksum mismatch` and `(26) --sigstore-bundle: bundle.json is not a readable Sigstore bundle`. Anyone able to write the cache directory, or simply an earlier unverified fetch of a bad artifact, gets it past a pinned digest or signature.
- Likely location: hook order: HttpCacheTransferHook answers without calling the later (inner) verification hooks, or those hooks wrap inside it (Checksum and Sigstore must be outside the cache).
- Acceptance check: the second command exits 61 (and the sigstore one non-zero) on a cache hit.

### EXT-305 [High] (new): `curl -L --cache-dir` run a second time writes an empty file with exit 0 (the cached redirect is not followed)

- Confidence: Confirmed
- Protocol/area: --cache-dir with -L
- Repro: server: `GET /redir` -> `301 Moved Permanently`, `Location: /target`, `Cache-Control: max-age=600`, body `moved\n`; `GET /target` -> `200`, `Cache-Control: max-age=600`, body `TARGET\n` (any small Python socket server). Then run twice with a fresh directory:
  `curl -sS -L --cache-dir cc http://127.0.0.1:P/redir -o o1 -w '%{http_code} %{size_download}\n'`
  `curl -sS -L --cache-dir cc http://127.0.0.1:P/redir -o o2 -w '%{http_code} %{size_download}\n'`
- Expected: both write `TARGET` (a cached redirect is still followed, as -L asks), as without --cache-dir.
- Actual: run 1: `200 7`. Run 2: `301 0`, `o2` is empty, exit 0, empty stderr, no request sent. `curl -i --cache-dir cc URL` afterwards shows the 301 head with `Content-Length: 6` and no body. In the other order (first without -L, then with -L) the second run prints the redirect's body `moved`, 301, `num_redirects` 0, exit 0, and never requests /target.
- Likely location: Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitLibrary/HttpCacheTransferHook.cs (AnswerFromCacheAsync writes the stored 3xx and never follows Location; IsStorable stores under the first URL a head belonging to the redirect with the body captured from the followed chain).
- Acceptance check: the second `-L` run writes `TARGET` and reports 200; a plain run afterwards writes `moved` with 301.

The `touches` above are the review's likely source files, or the nearest match where it named none; widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-307's acceptance check holds on the platforms it names.
- [x] EXT-305's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

- ADR-2002: --cache-dir is now the last transfer hook. Verified on Windows with the built curl against a loopback server: a hit with a wrong --checksum exits 61, --sigstore-bundle {} exits 26, a second -L run writes TARGET with 200, a plain run then writes moved with 301.
- Gates (2026-12-27): Curl.Api, Curl.Console, Extension.Abstractions and Extension.Composition at 100% line and branch, 0 failing members in a -Library run over 74 test projects with no failure; Extension.HttpCache 100/100, 146 members, 0 failing, worst CRAP 10 after one method was split (measured from its own tests). The solution-wide build and test box is left for CI.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 609c44a4 2f0d180f 1f86c427 722cb6df c271975f 5b435bc9.
- 2026-12-27: Doing -> Done. CI run 52178844630 passed
