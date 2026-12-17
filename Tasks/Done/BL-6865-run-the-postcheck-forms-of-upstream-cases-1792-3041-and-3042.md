---
id: BL-6865
title: Run the postcheck forms of upstream cases 1792, 3041 and 3042 in the case runner
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Conformance/Harness/Curl.Conformance.UnitLibrary/UpstreamPerlOneLiner.cs, Conformance/Harness/Curl.Conformance.UnitLibrary/UpstreamTest1792Script.cs, Conformance/Harness/Curl.Conformance.UnitLibrary/UpstreamPerlCheckLine.cs, Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-17
completed: 2026-12-17
---
# BL-6865 — Run the postcheck forms of upstream cases 1792, 3041 and 3042 in the case runner

## Goal

Upstream cases 1792, 3041 and 3042 run in Conformance's case runner and pass, so the gap office can measure them.

## Context

The harness did not interpret their postchecks (curl 8.24.0): 3041 and 3042 use exit((stat(FILE))[9] == EPOCH), 1792 runs tests/test1792.pl.

## Acceptance criteria

- [x] 1792, 3041 and 3042 are on PassingUpstreamCases.txt and pass; UpstreamTest1792ScriptTests, the == stat form and STALLDATA have unit tests.
- [x] Measure-CodeQuality -Library Curl.Conformance.UnitLibrary reports 0 failing members.

## Notes

Added the == form to UpstreamPerlOneLiner, UpstreamTest1792Script (registered in UpstreamPerlCheckLine), and STALLDATA in FtpTransferCommands (data connection stays open and silent after the 150). No Python or Perl. Gap/Tools/Measure-UpstreamCases.cs needs the same postcheck forms and STALLDATA if it has its own interpreter (coordinator, on gap).

## Log

- 2026-12-17: Created.
- 2026-12-17: Backlog -> Doing. Criteria at claim: fbecace0.
- 2026-12-17: Doing -> Backlog. re-claim after editing criteria
- 2026-12-17: Backlog -> Doing. Criteria at claim: 4833dd6e da42e991.
- 2026-12-17: Doing -> Done. Cases 1792, 3041 and 3042 run and pass; added the == stat form, test1792.pl emulation and STALLDATA; quality 0 failing members.
