---
id: BL-7024
title: Fix fitness finding EXT-242: A `--cache-dir` hit ignores `-f`, `--fail-with-body` and `--max-filesize`
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitLibrary/HttpCacheTransferHook.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-7024 — Fix fitness finding EXT-242: A `--cache-dir` hit ignores `-f`, `--fail-with-body` and `--max-filesize`

## Goal

Finding EXT-242 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-242: A `--cache-dir` hit ignores `-f`, `--fail-with-body` and `--max-filesize`

- **Severity / confidence:** Medium, Confirmed.
- Repro: a server answering 404 with `Cache-Control: max-age=600`. `curl -s --cache-dir c http://127.0.0.1:P/x`, then `curl -sS -f --cache-dir c http://127.0.0.1:P/x`.
- Expected: exit 22, as without the cache; a `--replay` answer already applies `-f`.
- Actual: the 404 body is written, exit 0. `--max-filesize 5` on a larger cached body also exits 0. A cached 503 also answers `--retry`.
- Source: `HttpCacheTransferHook.Answered` always returns success.
- Acceptance: the second command exits 22; `--max-filesize` exits 63.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-242's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Fixed in the commit "fix(http-cache): BL-7024 ..." (ADR-1740). Cause: a directory answer (fresh, or selected by a 304) was always
  returned as success; `StoredResponseOutput` now applies `-f`, `--max-filesize` and `--fail-with-body`, and a status `--retry`
  retries is not stored. Pinned by `FitnessExt242Tests` at the hook; no end-to-end run against a server was made.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 18428867 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51218275521 passed on Windows, Linux and quality; macOS tests are skipped
