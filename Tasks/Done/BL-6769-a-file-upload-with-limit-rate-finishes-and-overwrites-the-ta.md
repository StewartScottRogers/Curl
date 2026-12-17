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
completed: 2026-12-16
---
# BL-6769 - A file:// upload with --limit-rate finishes and overwrites the target

## Goal

curl -T file --limit-rate 1 file://target completes with the whole file written, so test1490 passes.

## Context

This is ADR-1641 step 3 (curl 8.24.0), filed by BL-6748. Upstream fix: `sendf: avoid truncating rate-limited file uploads [296]`.

Measured: test1490 (changed) runs `file://localhost/.../result1490.txt -T upload1490.txt --limit-rate 1` over an existing result file; upstream finishes and the file holds the upload. Curl does not finish within the harness's 20 seconds.

## Acceptance criteria

- [x] test1490 passes (exit 0, the existing file replaced by the upload bytes, no 20 second stall).
- [x] Case 1490 is added to `Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the behaviour without the upstream case (ADR-0482).
- [x] `powershell -NoProfile -File Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates, `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

The stall was the tool, not the file handler: the console wrapped the -T source in a RateLimitedUploadStream under --limit-rate, so a 20-byte upload at 1 byte a second took 20 seconds. curl 8.24.0's file_upload copies the whole file whatever the rate (sendf: avoid truncating rate-limited file uploads [296]), so CurlCommandRunner.AttemptInputsOf now takes the URL and hands a file:// upload over unwrapped (Curl.Console only; FileProtocolHandler unchanged, so the filed touches were widened to Curl.Console). Test: RateLimitedUploadStreamTests.RunAsync_FileUrlUploadUnderLimitRate_HandsTheHandlerTheWholeUploadInOneReadWithoutWaiting. Case 1490 is on the ratchet.

The BL-6768 risk (synchronous Dispose in UploadThenCloseAsync's catch) is in code this task does not touch, so it is filed apart as BL-6794 in Backlog.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 2048e411 b9dea143 095c3e65 b1ad44ec.
- 2026-12-16: Doing -> Done. A file:// upload under --limit-rate is no longer rate-limited and finishes whole; case 1490 passes
