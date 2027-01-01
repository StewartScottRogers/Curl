---
id: BL-7709
title: Convert line endings for -B on SMTP, IMAP, RTSP and TFTP uploads where curl does
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Smtp, Original/Protocols/Imap, Original/Protocols/Rtsp, Original/Protocols/Tftp]
requirement: none
created: 2027-01-01
completed:
---
# BL-7709 — Convert line endings for -B on SMTP, IMAP, RTSP and TFTP uploads where curl does

## Goal

-B on these protocols sends the bytes curl 8.24.0 sends on Linux.

## Context

Found while fixing BL-7705 (read only, not measured): curl off Windows treats -B as --crlf for uploads; HTTP, File, FTP and SFTP do, while SMTP, IMAP, RTSP and TFTP read ConvertLineEndings alone.

## Acceptance criteria

- [ ] Each protocol is measured against curl on Linux and has a unit test for what curl does with -B.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 65613f39.
