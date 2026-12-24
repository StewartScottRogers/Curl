---
id: BL-7093
title: Fix dotnet format findings in the Protocol.Abstractions and storage extension test files
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests, Extended/Protocols/S3/Curl.Extended.Protocol.S3.UnitTests, Extended/Protocols/GoogleCloudStorage/Curl.Extended.Protocol.GoogleCloudStorage.UnitTests, Extended/Protocols/AzureStorage/Curl.Extended.Protocol.AzureStorage.UnitTests, Extended/Protocols/OciRegistry/Curl.Extended.Protocol.OciRegistry.UnitTests]
requirement: none
created: 2026-12-22
completed: 2026-12-24
---
# BL-7093 — Fix dotnet format findings in the Protocol.Abstractions and storage extension test files

## Goal

`dotnet format --verify-no-changes` is clean for the six projects in `touches`.

## Context

Seen on 2026-12-22 while verifying BL-6984 (measured, `dotnet format <project> --verify-no-changes`): FINALNEWLINE findings in files that task did not change, such as `CurlUrlHostNameDisallowedRanges.cs`, `MailRequestOptions.cs`, `FitnessStd367Tests.cs` and each storage project's `FitnessExt161Tests.cs`; CHARSET in `FitnessStd404Tests.cs`; IMPORTS in the OciRegistry `FitnessExt164Tests.cs`.

## Acceptance criteria

- [x] `dotnet format <project> --verify-no-changes` exits 0 for each project in `touches`, and only whitespace, encoding and using order changed.

## Notes

- 2026-12-24 (session lane 7): done by one `dotnet format` pass over BL-7093, 7112, 7116, 7124, 7126, 7148, 7262 and 7265, in the one commit that names all eight. White space, final newlines, byte order marks and using order only. `--verify-no-changes` is clean for every project the eight name, and their fast tests pass. No ADR.

## Log

- 2026-12-22: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 9b0984a4.
- 2026-12-24: Doing -> Done. CI run 51658024460 passed
