---
id: BL-6862
title: Port libtest programs for cases 1923, 1925 and 1990 to the ratchet
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib1923.cs, Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib1925.cs, Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib1990.cs, Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/LibTestPrograms.cs, Conformance/LibTest/Curl.Conformance.LibTest.UnitTests/Lib1923Tests.cs, Conformance/LibTest/Curl.Conformance.LibTest.UnitTests/Lib1925Tests.cs, Conformance/LibTest/Curl.Conformance.LibTest.UnitTests/Lib1990Tests.cs, Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-17
completed:
---
# BL-6862 — Port libtest programs for cases 1923, 1925 and 1990 to the ratchet

## Goal

The harness runs the 8.24.0 libtest programs lib1923, lib1925 and lib1990, so upstream test1923, test1925 and test1990 pass.

## Context

Gap run 2026-12-17_1320 lists these three cases as harness-unsupported (libtest program not ported). Earlier ports: Lib1924.cs, Lib551.cs (BL-6780, BL-6820).

## Acceptance criteria

- [ ] test1923, test1925 and test1990 pass and are added to `PassingUpstreamCases.txt`.
- [ ] Each port has focused unit tests in `Curl.Conformance.LibTest.UnitTests`; any product fix has a unit test in its library's own test project.
- [ ] Measure-CodeQuality on each changed library reports no member outside the gates, `dotnet build` is clean and the fast tests are green.

## Notes

## Log

- 2026-12-17: Created.
- 2026-12-17: Backlog -> Doing. Criteria at claim: 31b3dd20 75b3dcb6 b9075639.
