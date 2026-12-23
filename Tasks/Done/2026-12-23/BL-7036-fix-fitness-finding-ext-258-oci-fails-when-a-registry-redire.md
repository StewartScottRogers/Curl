---
id: BL-7036
title: Fix fitness finding EXT-258: `oci://` fails when a registry redirects to itself
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/OciRegistry/Curl.Extended.Protocol.OciRegistry.UnitLibrary/Client/OciPullFlow.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-7036 — Fix fitness finding EXT-258: `oci://` fails when a registry redirects to itself

## Goal

Finding EXT-258 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-258: `oci://` fails when a registry redirects to itself

- **Severity / confidence:** Low, Confirmed (mock).
- Repro: a blob GET answered 307 to another path on the same registry, which also needs the token; `curl -u u:p oci://127.0.0.1:P/name@sha256:...`.
- Expected: the token is kept on the same origin, or the 401 is answered.
- Actual: the redirect is sent without `Authorization`, giving exit 67. Withholding the token from other hosts is correct.
- Source: `OciPullFlow.FollowRedirectsAsync`.
- Acceptance: exit 0 with the blob.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-258's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- 2026-12-22: Done. Cause: every redirect was followed without `Authorization`. A target with the registry's scheme, host and port now keeps it (ADR-1762).

Checked 2026-12-22 by session lane 7, which ran the two consumer test projects this change had skipped: Curl.Console.UnitTests 3895 passed, 42 skipped, 0 failed; Curl.Extension.Composition.UnitTests 89 passed, 1 failed (DpopWithRequestChangingHooksTests.Catalogue_DpopWithObliviousHttp_..., BL-7037, not this change).

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 8d8cee29 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51253904162 passed on Windows, Linux and quality; macOS tests are skipped
