---
id: BL-7124
title: Fix dotnet format findings in the OciRegistry sources and the FitnessExt161 and body-tap test files
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/OciRegistry, Extended/Protocols/S3, Extended/Protocols/GoogleCloudStorage, Extended/Protocols/AzureStorage, Extended/Abstractions]
requirement: none
created: 2026-12-22
completed: 2026-12-24
---
# BL-7124 — Fix dotnet format findings in the OciRegistry sources and the FitnessExt161 and body-tap test files

## Goal

`dotnet format --verify-no-changes` is clean for the projects named below.

## Context

Measured 2026-12-22 (BL-7105, BL-7036): IMPORTS in `OciPullFlow.cs`, `OciRegistryProtocolHandler.cs` and `FitnessExt164Tests.cs`; FINALNEWLINE in `TransferContextContentCodedBodyTap.cs`, its tests, and `FitnessExt161Tests.cs` of S3, GoogleCloudStorage and AzureStorage.

## Acceptance criteria

- [x] `dotnet format --verify-no-changes` is clean for those projects, with no behaviour change.

## Notes

- 2026-12-24 (session lane 7): done by one `dotnet format` pass over BL-7093, 7112, 7116, 7124, 7126, 7148, 7262 and 7265, in the one commit that names all eight. White space, final newlines, byte order marks and using order only. `--verify-no-changes` is clean for every project the eight name, and their fast tests pass. No ADR.

## Log

- 2026-12-22: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: aa141531.
- 2026-12-24: Doing -> Done. CI run 51658024460 passed
