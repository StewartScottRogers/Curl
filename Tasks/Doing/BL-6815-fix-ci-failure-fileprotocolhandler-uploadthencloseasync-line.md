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
completed:
---
# BL-6815 — Fix CI failure: FileProtocolHandler.UploadThenCloseAsync line 1030 uncovered on the Windows quality gate

## Goal

The Windows quality gate reports no failing member for FileProtocolHandler.UploadThenCloseAsync.

## Context

CI runs 49932066497 and 49927706555 failed on line 1030 (92.86% line, 83.33% branch) after BL-6794 changed the catch path to await CloseAsync(destination).

## Acceptance criteria

- [ ] Measure-CodeQuality.ps1 -Library Curl.Original.Protocol.File.UnitLibrary reports 0 failing members, without ExcludeFromCodeCoverage.
- [ ] dotnet build is clean and the File fast tests are green.

## Notes

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 98299437 4e6bd6d4.
