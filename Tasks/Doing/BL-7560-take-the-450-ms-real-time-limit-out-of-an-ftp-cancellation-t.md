---
id: BL-7560
title: Take the 450 ms real-time limit out of an FTP cancellation test
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitTests/FtpProtocolHandlerUploadTests.cs]
requirement: none
created: 2026-12-28
completed:
---
# BL-7560 — Take the 450 ms real-time limit out of an FTP cancellation test

## Goal

`ExecuteAsync_WriteFailedAndTheTransferIsCancelledInTheWait_EndsWithoutWaitingOutTheFullWait` passes or fails by what the code does, never by how busy the computer is.

## Context

Lane 5 saw it fail once under local coverage on 2026-12-28: 749 ms against a limit of 450 ms. It passed on the rerun and on GitHub. A red run on the shared branch or `master` for this reason holds up a merge.

## Acceptance criteria

- [ ] The test uses an injected clock or a signal instead of measured time, and still fails when the wait is not cut short (shown once by breaking the code on purpose).
- [ ] Other tests in the same file with a measured upper limit under 2 seconds are changed the same way, or Notes say there are none.
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 704ee605 869b4a1a efc6e1b7.
