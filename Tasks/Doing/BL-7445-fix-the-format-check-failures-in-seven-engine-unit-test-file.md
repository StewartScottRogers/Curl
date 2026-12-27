---
id: BL-7445
title: Fix the format check failures in seven Engine unit test files
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitTests]
requirement: none
created: 2026-12-27
completed:
---
# BL-7445 — Fix the format check failures in seven Engine unit test files

## Goal

The format check passes for Curl.Engine.UnitTests.

## Context

``dotnet format --verify-no-changes`` fails in Std418Tests.cs, FormAddCallNullFileNameTests.cs, MailRequestOptionsMappingTests.cs, ManagedEasyTransferTests.ResetInMulti.cs, ManagedMultiTransferTests.AddFailure.cs, ManagedMultiTransferTests.QueuedConnectTimeout.cs and ScpUploadThroughCurlApiTests.cs.

## Acceptance criteria

- [ ] ``dotnet format --verify-no-changes`` exits 0 for the project and its fast tests pass.

## Notes

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 2f8a3045.
