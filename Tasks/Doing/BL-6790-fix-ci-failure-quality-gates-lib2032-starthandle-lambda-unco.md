---
id: BL-6790
title: Fix CI failure Quality gates: Lib2032 StartHandle lambda uncovered
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Conformance/LibTest/Curl.Conformance.LibTest.UnitTests/Lib1978To2306Tests.cs]
requirement: none
created: 2026-12-16
completed:
---
# BL-6790 — Fix CI failure Quality gates: Lib2032 StartHandle lambda uncovered

## Goal
Quality gates show no failing member for Curl.Conformance.LibTest.UnitLibrary.


## Context
CI run 49875286112, Quality gates (windows-latest): Lib2032.cs:261 lambda <>c__DisplayClass18_0.<StartHandle>b__0(ReadOnlySpan<byte>) has 0% line coverage. First failing commit 07b4d4f848 (BL-6742). The write callback is never invoked by the fake engine; a unit test now invokes it.


## Acceptance criteria
- [ ] A Curl.Conformance.LibTest.UnitTests test invokes the write callback and checks the per-handle byte count
- [ ] Measure-CodeQuality.ps1 -Library Curl.Conformance.LibTest.UnitLibrary shows 0 failing


## Notes

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 7ca8cd7d 6ee463ab.
