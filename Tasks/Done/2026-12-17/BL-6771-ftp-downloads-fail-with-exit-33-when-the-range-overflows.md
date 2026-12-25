---
id: BL-6771
title: FTP downloads fail with exit 33 when the range overflows
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary/FtpDownloadWindow.cs, Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitTests, Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6771 - FTP downloads fail with exit 33 when the range overflows

## Goal

ftp:// -r with a number beyond 64 bits exits 33, as curl 8.24.0 does, so test1449 passes.

## Context

This is ADR-1641 step 3 (curl 8.24.0), filed by BL-6748. Upstream fix: `ftp: return the error from an invalid range on download [21]`.

Measured: test1449 (changed) runs `ftp://HOST:PORT/1449 -r 36893488147419103232-`: upstream exits 33 (CURLE_RANGE_ERROR) after the session set-up; Curl exits 0. (The missing trailing QUIT is BL-6760's, not this task's.)

## Acceptance criteria

- [x] test1449 passes (exit 33).
- [x] Case 1449 is added to `Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the behaviour without the upstream case (ADR-0482).
- [x] `powershell -NoProfile -File Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates, `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

FtpSession.EndWhenRangeTextNamesNoRange now returns exit 33 (Requested range was not delivered by the server) once the data connection is open, instead of ending with exit 0; as curl 8.24.0 (b5ca96a441), the connection is not kept, no Remembering line, no QUIT (ADR-1646). Listings end the same. The old BL-1333 test is repinned to 8.24.0 and gains the 64-bit overflow row; case 1449 is in the ratchet.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 7019ab0f b285784a 095c3e65 b1ad44ec.
- 2026-12-16: Doing -> Done. FTP download with unparsable -r text now exits 33 as curl 8.24.0; test1449 in ratchet
