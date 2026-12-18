---
id: BL-6873
title: Fix CI failure SurlyPackageMetadataTests.ConsoleProject_PacksItsWindowsToolWithoutAnExecutableSoTheInstallIsNotABatchFile after the symbol-packaging changes
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Hosts/Api/Curl.Api.UnitTests/SurlyPackageMetadataTests.cs]
requirement: none
created: 2026-12-17
completed:
---
# BL-6873 — Fix CI failure SurlyPackageMetadataTests.ConsoleProject_PacksItsWindowsToolWithoutAnExecutableSoTheInstallIsNotABatchFile after the symbol-packaging changes

## Goal

The Curl.Api.UnitTests fast tests pass again: the test selects the Windows managed-pack PropertyGroup of Curl.Console.csproj precisely.

## Context

BL-6869 added a second PropertyGroup conditioned on _IsPacking, so the test's Single() on that substring matched two groups.

## Acceptance criteria

- [ ] `dotnet test Hosts/Api/Curl.Api.UnitTests --filter TestCategory!=Integration` passes, and the test still asserts PublishAot, SelfContained and UseAppHost are false.

## Notes

## Log

- 2026-12-17: Created.
- 2026-12-17: Backlog -> Doing. Criteria at claim: 40595c5b.
