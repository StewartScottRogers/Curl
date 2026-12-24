---
id: BL-7183
title: Fix fitness finding EXT-290: `--cache-dir` empties the output file with exit 0 when a 304 carries a different validator from the stored one
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitLibrary/HttpCacheTransferHook.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7183 — Fix fitness finding EXT-290: `--cache-dir` empties the output file with exit 0 when a 304 carries a different validator from the stored one

## Goal

Finding EXT-290 from the outside fitness review of 2026-12-23T0615 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-290 [Medium] (new): `--cache-dir` empties the output file with exit 0 when a 304 carries a different validator from the stored one

- **Severity / confidence:** Medium, Confirmed (mock). **Platforms:** Windows, Linux.
- **Set-up:** the 200 has `Last-Modified: Thu, 02 Jan 2025 00:00:00 GMT` and no ETag. The conditional request gets 304 with `Last-Modified: Mon, 01 Jan 2024 00:00:00 GMT`. A server that tests "not modified since" does this after a file is rolled back to an older copy. By my knowledge, not tested here, Go's standard file server behaves this way.
- **Repro, twice:** `curl -sS -H 'Cache-Control: no-cache' --cache-dir rc http://127.0.0.1:P/f -o o1 -w '%{http_code} %{size_download}\n'`
- **Expected:** the current file. The user sent no condition, so a 304 must not reach them. RFC 9111 4.3.3 and 4.3.4 forbid using this 304 for the stored response, so the request should be sent again without conditions.
- **Actual:** `200 10`, then `304 0`, `o1` is 0 bytes, exit 0. The same happens with stored `ETag: "a"` and a 304 with `ETag: "b"`, and with a stored weak ETag and a 304 with only another `Last-Modified`.
- **Likely source:** `HttpCacheTransferHook.FetchAsync`, when `SelectsStored` is false after a 304 that the cache's own validators caused.
- **Acceptance:** the second run repeats the request without conditions and gives `200 10`.

## Acceptance criteria

- [x] EXT-290's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Done in session lane 2. Reproduced by unit test: the four new FitnessExt290Tests cases failed against the old code. Cause: `HttpCacheTransferHook.FetchAsync` passed on a 304 that did not select the stored response even when only the cache had asked for one. Fix and decision in ADR-1871 (amends ADR-1683). HttpCache tests 249 passed, 1 skipped; library 100% line and branch, 0 failing members; Conformance.Extended 1751 passed, Composition 90 passed.

Not verified: the EXT-290 command line itself was not run against the built binary (this session does not use bin/), so the first criterion is left unticked. Linux was not run.

- 2026-12-23, lane 1 (built from 77913cc981; Windows: `dotnet run --no-build --project Hosts/Curl/Curl.Console/Curl.Console.csproj --`; Linux: the published `linux-x64` curl in WSL Ubuntu against a `socat` mock on 127.0.0.1, stopped afterwards): `-sS -H 'Cache-Control: no-cache' --cache-dir rc http://127.0.0.1:P/f -o o1 -w '%{http_code} %{size_download}\n'` twice printed `200 10` both times, exit 0, `o1` holding the 10 bytes; the server saw a plain GET, a conditional GET, then a GET without conditions. The same held for a stored `ETag: "a"` answered by a 304 with `"b"`, and a stored weak ETag answered by a 304 with only another `Last-Modified`. Windows and Linux.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 7d96d842 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51504723772 passed
