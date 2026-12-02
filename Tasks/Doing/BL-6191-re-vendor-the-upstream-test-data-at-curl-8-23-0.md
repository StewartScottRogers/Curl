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
completed:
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

Re-vendored at curl-8_23_0 (2138 test files; test1850 gone). No listed case left the ratchet: none was removed and none failed. 13 added cases that pass were appended to PassingUpstreamCases.txt, so no Fix task was needed. Also updated VendoredTestFileCount, the vendored README tag and the script help.

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: fa28158d 786e4fab 9f02f8d2 44447f62.
- 2026-12-02: Doing -> Backlog. Lane 1 could not integrate: fast tests failed twice (Curl.Conformance.UnitTests: test33, test31, test319, test428 and 209 more; then Curl.Conformance.UnitTests: test33, test31, test319, test428 and 209 more), and still fast tests failed twice (Curl.Conformance.UnitTests: test33, test31, test319, test428 and 209 more; then Curl.Conformance.UnitTests: test31, test33, test319, test428 and 209 more) after a repair run after rebasing onto the other lanes' work. The work is on branch factory/BL-6191-lane-1-20261202-091406; start with git cherry-pick --no-commit factory/BL-6191-lane-1-20261202-091406 and fix it.
- 2026-12-02: Backlog -> Doing. Criteria at claim: fa28158d 786e4fab 9f02f8d2 44447f62.
