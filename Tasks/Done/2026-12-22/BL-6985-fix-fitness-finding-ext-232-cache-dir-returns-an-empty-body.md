---
id: BL-6985
title: Fix fitness finding EXT-232: `--cache-dir` returns an empty body with status 304 and exit 0 when a revalidation 304 repeats no validator
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitLibrary/CacheValidation.cs, Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitLibrary/HttpCacheTransferHook.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-6985 — Fix fitness finding EXT-232: `--cache-dir` returns an empty body with status 304 and exit 0 when a revalidation 304 repeats no validator

## Goal

Finding EXT-232 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-232: `--cache-dir` returns an empty body with status 304 and exit 0 when a revalidation 304 repeats no validator

- **Severity / confidence:** High (wrong result, empties the output file), Confirmed.
- Server: `python -m http.server` (Python 3.12). Its 304 carries only `Server` and `Date`.
- Repro, run twice: `curl -sS -H 'Cache-Control: no-cache' --cache-dir rc http://127.0.0.1:P/f.txt -o o1 -w '%{http_code} %{size_download}\n'`.
- Expected: `200 10` both times. RFC 9110 15.4.5 does not require `Last-Modified` in a 304.
- Actual: `200 10`, then `304 0`, exit 0, and `o1` is 0 bytes. It also happens after `Cache-Control: max-age=0`, with a Last-Modified-only or an ETag entry. nginx and Apache repeat the validators and work.
- Source: `Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitLibrary/CacheValidation.cs` (`SelectsStoredResponse`) and `HttpCacheTransferHook.FetchAsync`.
- Acceptance: the second run gives a 200 result with 10 bytes in `o1`.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-232's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Reproduced by the new tests before the fix. Decision in ADR-1683: a validator-less 304 selects the stored response unless the request carries its own condition.
- Also: a request `max-age` now revalidates a fresh stored response older than it (it was answered from the cache).
- Windows x64 end to end (built `curl.dll`, PowerShell loopback server sending a validator-less 304): `200 10` twice with `no-cache` and with `max-age=0`. Not run on Linux; the code has no platform branch.
- `Measure-CodeQuality.ps1 -Library Curl.Extension.HttpCache.UnitLibrary`: 0 failing members.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 5c44f3a1 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. A validator-less 304 gives the stored response under --cache-dir (afd39439a7, ADR-1683). CI run 51042655719 (68acf30af4; build, tests on all three systems and quality passed, two macOS side jobs were cancelled) passed build, tests (Windows, Linux, macOS) and quality.
