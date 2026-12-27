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
completed: 2026-12-27
---
# BL-7445 — Fix the format check failures in seven Engine unit test files

## Goal

The format check passes for Curl.Engine.UnitTests.

## Context

``dotnet format --verify-no-changes`` fails in Std418Tests.cs, FormAddCallNullFileNameTests.cs, MailRequestOptionsMappingTests.cs, ManagedEasyTransferTests.ResetInMulti.cs, ManagedMultiTransferTests.AddFailure.cs, ManagedMultiTransferTests.QueuedConnectTimeout.cs and ScpUploadThroughCurlApiTests.cs.

## Acceptance criteria

- [x] ``dotnet format --verify-no-changes`` exits 0 for the project and its fast tests pass.

## Notes

- 2026-12-27: `dotnet format` applied (blank space, final newlines, one import order); it then verifies clean, and 3734 fast tests passed.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 2f8a3045.
- 2026-12-27: Doing -> Done. CI run 52102725360 passed
