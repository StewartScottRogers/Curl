---
id: BL-7482
title: Fix fitness finding EXT-318: --content-digest fails correct transfers under -L and a completed -C -
priority: Medium
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/ContentDigest/Curl.Extension.ContentDigest.UnitLibrary, Extended/Features/ContentDigest/Curl.Extension.ContentDigest.UnitTests/UndeliveredContentTests.cs, Documentation/Planning/Decisions/ADR-2004-a-download-verifier-judges-the-whole-file-and-dane-asks-its-resolver-through-the-proxy.md]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7482 — Fix fitness finding EXT-318: --content-digest fails correct transfers under -L and a completed -C -

## Goal

EXT-318 from the outside fitness review of 2026-12-27T1135 no longer reproduce: Curl behaves as each acceptance check states.

## Context

From the outside fitness review of 2026-12-27T1135 (https://github.com/StewartScottRogers/Surly/blob/5925683054e5d7a06298bad8788d767ca3562360/DockerServerTests/reports/Curl-Fitness-Review-2026-12-27T1135.md), run against commit `0de3079344` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Stewart asked for its findings to be filed and worked, as Surly's message of 2026-12-27 says. STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Schannel-only text was judged against Windows' own curl 8.23.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Conformance/Known-Upstream-Curl-Defects.md` instead (ADR-1611). EXT- findings are judged against their specification, not against curl.

Check first that it still reproduces on the current branch, which has fixes the reviewed build lacks. `P` and `U` stand for a free local port and a server's URL. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. Test only against servers on this computer.

The findings, verbatim:

### EXT-318 [Medium] (new): `--content-digest` fails correct transfers with exit 56 under `-L`, and a completed `-C -`

- Confidence: Confirmed
- Protocol/area: --content-digest
- Repro: a. `GET /dredir` -> 302 `Location: /dtarget`, body `go there\n` with a correct `Content-Digest` of that body; `/dtarget` -> 200 `OK\n` with its correct digest. `curl -sS -L --content-digest URL/dredir`
  b. `res` holds `OK\n`; server answers the ranged request 416 with `Content-Range: bytes */3`, an error body and its correct digest. `curl -sS -C - --content-digest URL/d416 -o res`
- Expected: a. `OK`, exit 0 (as with --checksum). b. exit 0, as without --content-digest ("already complete").
- Actual: both: `curl: (56) Content-Digest sha-256 does not match the response body`, exit 56; a. writes nothing of the target (the redirect is not followed).
- Likely location: ContentDigestTransferHook.HasContentToCheck: the suppressed redirect / 416 body is compared (ChecksumTransferHook.IsFollowedRedirect handles the redirect, this hook does not).
- Acceptance check: a prints OK exit 0; b exits 0.

The `touches` above are the review's likely source files, or the nearest match where it named none; widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-318's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

- Done in e9b7bca250, session lane 6, 2026-12-27; ADR-2004. Both cases still ended with exit 56 on Windows.
- Cause: the hook compared the digest with an empty body whenever curl left the content out. It is not judged now for a redirect `-L`
  follows, a 416 to a `-C` download that is complete, or a whole answer as long as the `-C` offset, which curl does not read (a third case, found here).
- A wrong digest still ends with exit 56: on the last response of a chain, without `-L`, on a resumed part, on an empty answer and on a 416 to a request with a body.
- `Repr-Digest` covers the whole representation, so a 206 that is only a part cannot be judged by it; a 206 whose `Content-Range` is all of it now is.
- Run end to end on Windows and Linux.
- The end-to-end runs came before a last restructuring for the coverage and complexity gates; the final code is covered by the unit tests and the full check on GitHub.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 6a15d8e0 1f86c427 722cb6df c271975f 5b435bc9.
- 2026-12-27: Doing -> Done. CI run 52198060877 passed
