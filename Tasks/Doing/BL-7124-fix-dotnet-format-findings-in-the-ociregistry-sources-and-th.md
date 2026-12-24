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
completed:
---
# BL-7124 — Fix dotnet format findings in the OciRegistry sources and the FitnessExt161 and body-tap test files

## Goal

`dotnet format --verify-no-changes` is clean for the projects named below.

## Context

Measured 2026-12-22 (BL-7105, BL-7036): IMPORTS in `OciPullFlow.cs`, `OciRegistryProtocolHandler.cs` and `FitnessExt164Tests.cs`; FINALNEWLINE in `TransferContextContentCodedBodyTap.cs`, its tests, and `FitnessExt161Tests.cs` of S3, GoogleCloudStorage and AzureStorage.

## Acceptance criteria

- [ ] `dotnet format --verify-no-changes` is clean for those projects, with no behaviour change.

## Notes

## Log

- 2026-12-22: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: aa141531.
