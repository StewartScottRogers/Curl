---
id: BL-6776
title: --etag-save writes only after the transfer succeeded
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/CurlCommandRunner.EtagFiles.cs, Hosts/Curl/Curl.Console.UnitTests, Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6776 - --etag-save writes only after the transfer succeeded

## Goal

The ETag file is written once, after the final response succeeded, and left alone otherwise, so test3038, test3110, test3111 and test3112 pass.

## Context

This is ADR-1641 step 3 (curl 8.24.0), filed by BL-6748. Upstream fix: `tool: defer etag-save write until transfer completes [365]`.

Measured: test3038 (changed: -J, --show-headers and --etag-save together must not open the output) fails at etag file byte 0; test3110 (new, partial transfer keeps the old ETag `"old"`), test3111 (new, `--retry 1 --retry-all-errors`: the ETag of the failed attempt is discarded) and test3112 (new, `-L --fail-with-body`: a redirect's ETag is not saved when the final response fails) fail at byte 1 of the ETag file.

## Acceptance criteria

- [x] test3038, test3110, test3111 and test3112 pass.
- [x] Cases 3038, 3110, 3111 and 3112 are added to `Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the behaviour without the upstream case (ADR-0482).
- [x] `powershell -NoProfile -File Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates, `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Upstream fix 05e974cce5 (curl 8.24.0): the ETag is buffered during header reception and written only after the transfer and its output file close succeeded, dropped before a retry. Curl: EtagSaveStream now keeps the last 200-399 ETag line (RunningTransferState.KeptEtag, cleared at each attempt); CurlCommandRunner.SaveKeptEtagAsync writes it after the transfer's result is final and successful, for a file (truncate) or standard output (after the body). A failed save prints curl: Failed writing etag (unless -s without -S) and ends with exit 23 (Failure writing output to destination), replacing the old per-header-write failure (client returned ERROR on write of N bytes). Special-file (pipe, device) save keeps failing as BL-6238 measured on 8.18; not re-measured on 8.24 (no 8.24 binary here). Cases 3038, 3110, 3111, 3112 added to the ratchet. Measure-CodeQuality -Library Curl.Console: 0 failing members.
## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: efd91aea e07ea10d 095c3e65 b1ad44ec.
- 2026-12-16: Doing -> Done. Etag saved only after a successful transfer; cases 3038, 3110-3112 on the ratchet
