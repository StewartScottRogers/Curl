---
id: BL-6769
title: A file:// upload with --limit-rate finishes and overwrites the target
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/File/Curl.Original.Protocol.File.UnitLibrary/FileProtocolHandler.cs, Original/Protocols/File/Curl.Original.Protocol.File.UnitTests, Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-16
completed:
---
# BL-6769 - A file:// upload with --limit-rate finishes and overwrites the target

## Goal

curl -T file --limit-rate 1 file://target completes with the whole file written, so test1490 passes.

## Context

This is ADR-1641 step 3 (curl 8.24.0), filed by BL-6748. Upstream fix: `sendf: avoid truncating rate-limited file uploads [296]`.

Measured: test1490 (changed) runs `file://localhost/.../result1490.txt -T upload1490.txt --limit-rate 1` over an existing result file; upstream finishes and the file holds the upload. Curl does not finish within the harness's 20 seconds.

## Acceptance criteria

- [ ] test1490 passes (exit 0, the existing file replaced by the upload bytes, no 20 second stall).
- [ ] Case 1490 is added to `Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt`.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the behaviour without the upstream case (ADR-0482).
- [ ] `powershell -NoProfile -File Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates, `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 2048e411 b9dea143 095c3e65 b1ad44ec.
