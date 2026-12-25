---
id: BL-6815
title: Fix CI failure: FileProtocolHandler.UploadThenCloseAsync line 1030 uncovered on the Windows quality gate
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/File/Curl.Original.Protocol.File.UnitLibrary/FileProtocolHandler.cs, Original/Protocols/File/Curl.Original.Protocol.File.UnitTests/FileDownloadCurl824Tests.cs]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6815 — Fix CI failure: FileProtocolHandler.UploadThenCloseAsync line 1030 uncovered on the Windows quality gate

## Goal

The Windows quality gate reports no failing member for FileProtocolHandler.UploadThenCloseAsync.

## Context

CI runs 49932066497 and 49927706555 failed on line 1030 (92.86% line, 83.33% branch) after BL-6794 changed the catch path to await CloseAsync(destination).

## Acceptance criteria

- [x] Measure-CodeQuality.ps1 -Library Curl.Original.Protocol.File.UnitLibrary reports 0 failing members, without ExcludeFromCodeCoverage.
- [x] dotnet build is clean and the File fast tests are green.

## Notes

Cause: an await inside a catch block that ends in a rethrow makes the compiler emit a closing-brace sequence point the coverage collector never hits (line 1030, one branch). Fix: catch stores the failure, the destination closes after the try, then the failure is rethrown with a plain throw; no new test needed, existing BL-6794 tests cover every path. Measure-CodeQuality on the library: 100% line, 100% branch, 0 failing members; its File tests ran green.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 98299437 4e6bd6d4.
- 2026-12-16: Doing -> Done. UploadThenCloseAsync no longer awaits inside a catch; the library measures 100% line and branch, 0 failing members
