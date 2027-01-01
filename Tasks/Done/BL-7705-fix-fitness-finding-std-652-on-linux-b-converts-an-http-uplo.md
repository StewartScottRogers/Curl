---
id: BL-7705
title: Fix fitness finding STD-652: on Linux -B converts an HTTP upload as curl does
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http, Hosts/Curl]
requirement: none
created: 2027-01-01
completed: 2027-01-01
---
# BL-7705 — Fix fitness finding STD-652: on Linux -B converts an HTTP upload as curl does

## Goal

On Linux -B with -T, -d and -F sends the bytes and framing curl 8.24.0 sends.

## Context

Surly DockerServerTests/reports/Curl-Fitness-Review-2027-01-01T0150.md (commit 34656a5c1), reviewing v1.0.2; read it with gh api repos/StewartScottRogers/Surly/contents/<path>. The report gives the command, expected and actual.

## Acceptance criteria

- [x] A focused unit test reproduces the finding, failing without the fix and passing with it, or the Notes prove it no longer reproduces.
- [x] The finding's acceptance check in the report is met.

## Notes

Cause: HttpProtocolHandler converted line endings for --crlf only. Off Windows it now does so for -B too (ConvertsAsciiUploads), as the File and SFTP handlers do. Test: UseAsciiUploadLineEndingTests (both platform branches). -d and -F take the same framing path as --crlf; the Linux requests were not re-captured against curl here, the expected bytes are the report's. Read only, not measured: SMTP, IMAP, RTSP and TFTP take --crlf but not -B.

Stopped 2027-01-01 at the factory's close. Its commits reached GitHub with the factory-close push and have not been through CI. Next: close it when a green CI run covers it (DarkFactory/SessionLanes/Handover.md).

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 9ae3dc7a d3edcb24.
- 2027-01-01: Doing -> Done. CI run 53177861323 passed
