---
id: BL-6842
title: Close GF-0143: The reference cross-check compares elapsed -w times byte for byte, so a case printing them can never match
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Conformance.UnitLibrary, Curl.Conformance.UnitTests]
requirement: none
created: 2026-12-16
completed: 2026-12-17
---
# BL-6842 — Close GF-0143: The reference cross-check compares elapsed -w times byte for byte, so a case printing them can never match

## Goal

Curl behaves as curl 8.24.0 does for every item of gap finding GF-0143 (The reference cross-check compares elapsed -w times byte for byte, so a case printing them can never match), so a later gap analysis measures each of `behaviour:test1697` as `match`.

## Context

- Finding: GF-0143, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: Low. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `behaviour:test1697`.
- Targeted curl version: 8.24.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.24.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

test1697: expected 'reference curl exits 0; stdout 45 bytes: pre=0.001217\x0D\x0Apost=0.001217\x0D\x0Astart=0.005254\x0D\x0A', actual 'stdout differs at byte 7' (evidence 'was match; in-process and out-of-process differ'). Curl printed pre=0.074662, post=0.080553, start=0.087691. All six values are non-zero, which is all the case's <stripfile> and <verify> ask, and the case passes in process. The digits are elapsed times and change on every run of either binary. Reproduce: powershell -NoProfile -File Gap/Tools/Measure-ReferenceCrossCheck.ps1 with the run's work-windows/behaviour-unchecked.json and Curl.Console build, then compare C:/curl-crosscheck/recorded/1697.

Suggestion, copied from the finding:

No Curl product change is needed: Curl already sets the three timers after a successful transfer, as curl 8.24.0 does. The cross-check has to stop comparing elapsed times, either by applying the case's own <stripfile> to both outputs or by replacing non-zero %{time_*} values with one token, as it already does for 'after <n> ms'. That is gap office work for an interactive session, in Measure-ReferenceCrossCheck.ps1. If the case expander has to hand over the <stripfile> rules, expose them from Curl.Conformance.UnitLibrary's upstream case parser.

## Acceptance criteria

- [x] `behaviour:test1697`: Curl answers what curl 8.24.0 answers, `reference curl exits 0; stdout 45 bytes: pre=0.001217\x0D\x0Apost=0.001217\x0D\x0Astart=0.005254\x0D\x0A`, so the item measures `match`.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

- 2026-12-17: gap commit e9a7f8de7f (PR #499). Measure-ReferenceCrossCheck.ps1 now replaces every non-zero six-decimal seconds value in stdout with one token (Set-FixedElapsedSeconds), as test1697 stripfile does; zero stays. Self-test extended and passing. GF-0143 closes on the next gap run.

## Log

- 2026-12-16: Created.
- 2026-12-17: Backlog -> Doing. Criteria at claim: 847ce9b5 1fd5de8c 28346828.
- 2026-12-17: Doing -> Done. GF-0143 closed by gap run 2026-12-17_1320
