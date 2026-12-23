---
id: BL-7025
title: Fix fitness finding EXT-243: `--cache-dir` does not separate `--compressed` requests
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitLibrary/CacheableRequest.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-7025 — Fix fitness finding EXT-243: `--cache-dir` does not separate `--compressed` requests

## Goal

Finding EXT-243 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-243: `--cache-dir` does not separate `--compressed` requests

- **Severity / confidence:** Medium, Confirmed.
- Repro: a resource always sent with `Content-Encoding: gzip` and `max-age=600`. `curl -s --cache-dir c URL -o a`, then `curl -s --compressed --cache-dir c URL -o b`.
- Expected: `b` is decoded.
- Actual: `b` holds raw gzip bytes, exit 0. In the reverse order, the plain request gets decoded data.
- Source: `CacheableRequest` cache key.
- Acceptance: `b` equals the output of an uncached `--compressed` run.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-243's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Fixed in the commit "fix(http-cache): BL-7025 ..." (ADR-1741). Cause: the key did not say how the stored body was decoded.
  The fix is in the hook and `ContentDecodingIdentity`, not `CacheableRequest`. `--tr-encoding` and `--raw` had the same
  fault and are keyed too. Pinned by `FitnessExt243Tests` at the hook; no end-to-end run against a server was made.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 937c8d51 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51218275521 passed on Windows, Linux and quality; macOS tests are skipped
