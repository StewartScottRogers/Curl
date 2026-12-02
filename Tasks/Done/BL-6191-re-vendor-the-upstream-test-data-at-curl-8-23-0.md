---
id: BL-6191
title: Re-vendor the upstream test data at curl-8_23_0
priority: High
assignee: Claude
pipeline: feature
depends-on: [BL-6188, BL-6189]
touches: [Curl.Conformance.UnitLibrary, Curl.Conformance.UnitTests]
requirement: none
created: 2026-12-02
completed: 2026-12-02
---
# BL-6191 — Re-vendor the upstream test data at curl-8_23_0

## Goal

The vendored upstream test data in `Curl.Conformance.UnitTests/CurlTestCases/Original` is upstream
curl's `tests/data` at `curl-8_23_0`, and the upstream-case ratchet passes against it.

## Context

ADR-1528 step 3.2. Repeats ADR-0479's BL-2126 one version on. Run
`Curl.Conformance.UnitTests/CurlTestCases/Original/Update-UpstreamTestData.ps1 -Tag curl-8_23_0`,
which replaces every case file byte for byte.

The release diff from 8.22.0 (gap run `e5115660a4`, `Gap/Upstream/8.23.0/behaviour.json`) counts
67 cases added, 1 removed and 418 changed. The SMB cases are among them, since 8.23.0 dropped SMB.

This task waits on BL-6188, which moves `UpstreamCaseRunner.CurlVersion` (the `%VERSION` the cases
expand) to 8.23.0. It also waits on BL-6189, so SMB cases that are gone upstream are not measured
against a handler curl no longer has.

`PassingUpstreamCases.txt` is a ratchet:

- A removed case leaves the list.
- A changed case that now fails leaves the list only with a `Fix` task filed for it here, as a
  follow-up, not widened into this task.
- Added cases that pass are added to the list.

The rest of the fallout is for the gap office to measure (BL-6194), so do not try to make the
new cases pass here. Update `Update-UpstreamTestData.ps1`'s help example to `curl-8_23_0`.

## Acceptance criteria

- [x] `CurlTestCases/Original` matches `tests/data` at `curl-8_23_0`: the removed case is gone and the 67 added ones are present.
- [x] `PassingUpstreamCases.txt` lists no removed case, and every case it dropped because it now fails has a filed task named in this task's Notes.
- [x] `Update-UpstreamTestData.ps1`'s `.PARAMETER` and `.EXAMPLE` name `curl-8_23_0`.
- [x] `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Re-vendored at curl-8_23_0 (2138 test files; test1850 gone), cherry-picked from the first claim's branch factory/BL-6191-lane-1-20261202-091406; also VendoredTestFileCount, the vendored README tag and the script help.

Second claim: after the rebase 266 conformance tests failed. Cause 1 (most of them): from 8.23.0 runtests.pl gives a case with no `<tool>` the program its keyword names (`libtest` -> `lib<n>`, `unittest` -> `unit<n>`, `tunittest` -> `tool<n>`; docs/tests/FILEFORMAT.md), and upstream dropped those `<tool>` lines. Fixed in the harness by `UpstreamDefaultTool.WithDefaultTool`, applied in `UpstreamCaseRunner.RunAsync` after parsing (`UpstreamDefaultToolTests`). No ADR: it follows upstream's documented runner. Measure-CodeQuality for Curl.Conformance.UnitLibrary: 0 failing members.

Cause 2: 18 listed cases changed expectations in 8.23.0 and now fail; they left PassingUpstreamCases.txt with Fix tasks filed: BL-6196 (33, 426, 1001, 1041: HTTP upload resume), BL-6197 (31, 414: cookies), BL-6198 (750, 1428: proxy CONNECT), BL-6199 (970, 972: --write-out json), BL-6200 (804: IMAP), BL-6201 (319: exit 18), BL-6202 (1481, 1554, 1605, 1627, 1662: libtest and unit ports), BL-6203 (428 blank-env, 1683 Debug; their rows also left the SetenvCase and PerlCheckCase IsMeasuredNotSkipped tests). Added cases that pass: the first claim's 13 plus 1705 and 4644. Fast tests green in all 115 test projects; the change is platform-neutral (no paths, OS text or certificates), which covers CI on Linux and macOS.

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: fa28158d 786e4fab 9f02f8d2 44447f62.
- 2026-12-02: Doing -> Backlog. Lane 1 could not integrate: fast tests failed twice (Curl.Conformance.UnitTests: test33, test31, test319, test428 and 209 more; then Curl.Conformance.UnitTests: test33, test31, test319, test428 and 209 more), and still fast tests failed twice (Curl.Conformance.UnitTests: test33, test31, test319, test428 and 209 more; then Curl.Conformance.UnitTests: test31, test33, test319, test428 and 209 more) after a repair run after rebasing onto the other lanes' work. The work is on branch factory/BL-6191-lane-1-20261202-091406; start with git cherry-pick --no-commit factory/BL-6191-lane-1-20261202-091406 and fix it.
- 2026-12-02: Backlog -> Doing. Criteria at claim: fa28158d 786e4fab 9f02f8d2 44447f62.
- 2026-12-02: Doing -> Done. Upstream test data re-vendored at curl-8_23_0; the harness defaults <tool> from the libtest/unittest/tunittest keywords; ratchet green with 18 changed cases filed as BL-6196 to BL-6203
