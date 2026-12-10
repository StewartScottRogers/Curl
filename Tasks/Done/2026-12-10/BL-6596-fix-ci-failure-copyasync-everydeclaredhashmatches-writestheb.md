---
id: BL-6596
title: Fix CI failure CopyAsync_EveryDeclaredHashMatches_WritesTheBytesAndLeavesNoTemporaryFile on macOS
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests/StorageDownloadVerificationTests.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/StorageDownloadVerification.cs]
requirement: none
created: 2026-12-09
completed: 2026-12-09
---
# BL-6596 — Fix CI failure CopyAsync_EveryDeclaredHashMatches_WritesTheBytesAndLeavesNoTemporaryFile on macOS

## Goal

`StorageDownloadVerificationTests.CopyAsync_EveryDeclaredHashMatches_WritesTheBytesAndLeavesNoTemporaryFile` passes reliably on Windows, Linux and macOS.

## Context

CI run 48314584338 (commit `9a6558bfcf`, job `Build and test (macos-latest)`) failed with `Assert.AreEqual(before, Directory.GetFiles(Path.GetTempPath(), spoolName).Length)`: Expected values to be equal. The test was added by BL-6585 (EXT-180, ADR-1566). It counts spool files matching a name pattern in the shared system temp folder before and after the copy, so any other test (or test process) that creates a spool file in the same folder at the same time changes the count. Windows and Linux passed in the same run, so this is most likely that race, not a leak. Fix it deterministically: for example, let `StorageDownloadVerification` take the spool directory (or a file-system seam) so the test gives it a private temporary directory it creates and deletes, and assert that directory is empty afterwards. If it turns out to be a real leak on macOS (a temp file not deleted because of a still-open handle), fix the code.

## Acceptance criteria

- [x] The test no longer reads a folder other tests write to; it asserts on a directory it owns.
- [x] `dotnet build -warnaserror` is clean and the `Curl.Protocol.Abstractions.UnitTests` fast tests are green.

## Notes

## Log

- 2026-12-09: Created.

## Notes
Cause: the test counted curl-download-*.tmp files in the shared system temp folder, which parallel tests also write to. Fix: StorageDownloadVerification.CopyAsync takes an optional spoolDirectory (default: system temp); the test uses its own directory. Callers (S3, GCS, Azure) unchanged. Not verified on macOS.
- 2026-12-09: Backlog -> Doing. Criteria at claim: 93ecffe9 6439ee4f.
- 2026-12-09: Doing -> Done. spool directory seam; test owns its directory
