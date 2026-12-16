---
id: BL-6786
title: -J treats an empty Content-Disposition filename as no filename
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
[Hosts/Curl/Curl.Console/CurlCommandRunner.HeaderOutput.cs, Hosts/Curl/Curl.Console.UnitTests, Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-16
completed:
---
# BL-6786 — -J treats an empty Content-Disposition filename as no filename

## Goal

With -J -O, a Content-Disposition of `filename=""` leaves the name taken from the URL, so test1210 passes.

## Context

This is ADR-1641 step 3 (curl 8.24.0), filed by BL-6748. Upstream fixes: `tool_cb_hdr: treat an empty -J filename as no filename [65]` and `tool_cb_hdr: do not truncate existing file on filename-less C-D header [101]` (the second is test1718, which already passes).

Measured: test1210 (changed, now two URLs `.../1210?junk` and `.../12100002` with `-J -O -O --output-dir LOGDIR`) fails at file 12100002: the second response carries `Content-Disposition: attachment; filename=""` and body `54321`; upstream writes it to the file named from the URL path, `12100002`, with the body `54321\n`; Curl does not produce that file.

## Acceptance criteria

- [ ] test1210 passes (both files written, the second as `12100002` holding `54321`).
- [ ] Case 1210 is added to `Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt`.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the behaviour without the upstream case (ADR-0482).
- [ ] `powershell -NoProfile -File Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates, `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 23213e36 2fec1c63 095c3e65 b1ad44ec.
