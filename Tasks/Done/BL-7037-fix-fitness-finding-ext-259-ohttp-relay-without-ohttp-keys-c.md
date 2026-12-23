---
id: BL-7037
title: Fix fitness finding EXT-259: `--ohttp-relay` without `--ohttp-keys` contacts the target directly, and help does not say so
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/ObliviousHttp/Curl.Extension.ObliviousHttp.UnitLibrary, Extended/Features/ObliviousHttp/Curl.Extension.ObliviousHttp.UnitTests, Documentation/Planning/Decisions]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-7037 — Fix fitness finding EXT-259: `--ohttp-relay` without `--ohttp-keys` contacts the target directly, and help does not say so

## Goal

Finding EXT-259 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-259: `--ohttp-relay` without `--ohttp-keys` contacts the target directly, and help does not say so

- **Severity / confidence:** Low, Confirmed.
- Repro: `curl --ohttp-relay http://127.0.0.1:PR/ http://127.0.0.1:P/secretpath`.
- Expected: help warns that the target sees the client's address (ADR-1157 documents the direct fetch).
- Actual: P receives `GET /.well-known/ohttp-gateway` straight from the client.
- Source: the ohttp-relay extension description.
- Acceptance: the help text states it.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-259's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Reproduced from the code and tests: without `--ohttp-keys` the hook fetched `/.well-known/ohttp-gateway` from the target directly.
Fixed by failing closed (ADR-1748): `--ohttp-relay` without `--ohttp-keys` is exit 2, `--ohttp-relay needs --ohttp-keys`, and no
server is contacted. Both options' help says so, and that a keys URL is fetched directly. New tests failed before the fix.
Verified on Windows: ObliviousHttp.UnitTests 172 passed; Conformance.Extended.UnitTests 1751 passed, 1 skipped; no failing member.
CI run 51250394245 then failed one stale test in Extension.Composition.UnitTests (DPoP beside `--ohttp-relay` with no keys); it now gives `--ohttp-keys` too. Composition.UnitTests: 90 passed.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: f1fc47a0 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51253904162 passed on Windows, Linux and quality; macOS tests are skipped
