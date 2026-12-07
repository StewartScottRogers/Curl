---
id: BL-6345
title: Run 8.23.0 libtest cases that name their program by the libtest keyword, not a tool line
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Conformance.UnitLibrary/UpstreamCaseScreening.cs, Curl.Conformance.UnitTests/UpstreamCaseScreeningTests.cs]
requirement: none
created: 2026-12-03
completed: 2026-12-03
---
# BL-6345 — Run 8.23.0 libtest cases that name their program by the libtest keyword, not a tool line

## Goal

The conformance harness runs an upstream curl 8.23.0 libtest case that has the `libtest` keyword and no `<client><tool>` line through its ported program `lib<N>`, as upstream's runtests does.

## Context

- In the 8.23.0 `tests/data`, libtest cases no longer carry `<client><tool>lib<N></tool>`. They have the keyword `libtest` instead, and runtests derives the program from the test number. Examples: test520, test670, test1156. Compare the vendored copies, which still have `<tool>`.
- `UpstreamCaseScreening.LibTestProgramName` reads the program only from `<tool>`, so such a case runs as plain curl and fails with wrong protocol bytes.
- The gap tool works around it for now: `Gap/Tools/Measure-UpstreamCases.cs` on the `gap` branch, commit 779f519c2d, inserts `<tool>lib%TESTNUMBER</tool>` when the keyword is present, `<tool>` is absent and there is no `unittest` feature. Lanes must not read or change `Gap/`; this description is all the context needed.
- Check the 8.23.0 `tests/libtest` sources and runtests for the exact rule, for example cases whose program is shared or named differently. The 8.23.0 data is at `%LOCALAPPDATA%\Curl\gap\upstream\8.23.0\tests\`.
- Once this lands, the gap tool's workaround can be removed in an interactive session.

## Acceptance criteria

- [x] `UpstreamCaseScreening` gives a case with the `libtest` keyword and no `<tool>` the program upstream runtests would run, and leaves cases with a `<tool>` line unchanged. Unit tests in `UpstreamCaseScreeningTests` cover both, plus a case with neither.
- [x] Upstream 8.23.0 cases 520, 670 and 1156 pass through the manual runner (`CURL_UPSTREAM_CASE=<n>`, `--filter "TestCategory=Manual"`) when it is pointed at the 8.23.0 data, or Notes say why the manual runner reads only the vendored data.
- [x] `dotnet build -warnaserror` is clean, the Conformance fast tests are green, and `Measure-CodeQuality.ps1 -Library Curl.Conformance.UnitLibrary` shows 0 members outside a gate.

## Notes

- The runner already added the default tool through `UpstreamDefaultTool.WithDefaultTool` (BL-6191) before screening, so cases 520, 670 and 1156 passed through the manual runner before this change (vendored data is 8.23.0, keyword-only). The rule (runtests 8.23.0): no `<tool>` plus keyword `libtest` runs `lib<testnumber>`. `FindSkipReason` now applies the same default itself, so a direct caller gets it too.

## Log

- 2026-12-03: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: e70194fb 9905f444 8c785068.
- 2026-12-03: Doing -> Done. FindSkipReason applies the libtest-keyword default tool; cases 520, 670, 1156 pass
